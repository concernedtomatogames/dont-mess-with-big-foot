"""Makes Wheelchair.blend: a wheelchair for the forest that any character can use, with knobby tires, the paint of the van and no
handles behind, because nobody has to push it. One mesh with a small skeleton, so that its wheels turn: see Wheelchair.cs.

Run headless from the repository root, after paint_wheelchair.py:
  blender -b --factory-startup -P ArtSource/Wheelchair/build_wheelchair.py -- [--force] [--render FOLDER]

It never replaces a file that it already made unless --force says so, because it is meant to be edited by hand.

Coordinates are Unity's, in meters: x is right, y is up and z is forward. It is made for the skeleton that all characters share
(ArtSource/Adventurer/rig.py): thighs of 25 cm, and hips that are 50 cm above the ground when they sit.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path[:0] = [os.path.join(HERE, "..", one) for one in ("Cabin", "Forest", "Things")]
import looks  # noqa: E402
import sheets  # noqa: E402
from kit import Kit, to_blender  # noqa: E402
from things import AHEAD, RIGHT, UP, around, sheet  # noqa: E402

CHAIR = "Autumn_Wheelchair"
SKELETON = "WheelchairSkeleton"
WHEEL, CASTER = .27, .055       # how big the wheels are, from the middle to the ground
AXLE = Vector((.232, .2685, -.07))
LEAN = math.radians(6)          # the big wheels are wider apart on the ground than above
FORK = Vector((.148, .215, .165))       # where the small wheels turn to the side
TRAIL = .030                    # how far behind it they touch the ground


def mirrored(p, side):
    return Vector((p[0] * side, p[1], p[2]))


def curve(points, count):
    """Smooth through the points."""
    p = [Vector(one) for one in points]
    p = [2 * p[0] - p[1], *p, 2 * p[-1] - p[-2]]
    out = []
    for k in range(count + 1):
        t = k / count * (len(p) - 3)
        i = min(int(t), len(p) - 4)
        f = t - i
        a, b, c, d = p[i:i + 4]
        out.append(.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3))
    return out


def wheel(level, side):
    """A big wheel, from its hub outwards."""
    fine = level == 0
    kit = Kit(fine)
    out = Matrix.Rotation(LEAN * side, 3, "Z") @ (RIGHT * side)
    turn = RIGHT.rotation_difference(out).to_matrix()
    center = mirrored(AXLE, side)
    sides = (28, 16, 9)[level]

    def at(angle, r, h):
        return center + turn @ (UP * math.sin(angle) + AHEAD * math.cos(angle)) * r + out * h

    kit.lathe([(.224, -.016), (.236, -.021), (.254, -.018), (.260, 0), (.254, .018), (.236, .021), (.224, .016)] if level < 2 else
              [(.224, -.016), (.266, 0), (.224, .016)], center, out, sides, ("tire", 0, 1, 1, 0), sharp=60)
    if fine:
        # Blocks of rubber that stand out, in two rows that take turns.
        count = 22
        for k in range(count * 2):
            angle, row = math.pi * k / count, 1 if k % 2 else -1
            half = math.pi / count * .62
            low, top = .250, .2705

            def corner(a, h, r):
                # From the middle of the tire to its shoulder, which is lower.
                shoulder = h * row > 0
                return at(angle + a * half * (1 if r == low else .8), r - .006 * shoulder, row * (.020 if shoulder else 0))

            corners = {(a, h, r): corner(a, h, r) for a in (-1, 1) for h in (-1, 1) for r in (low, top)}
            middle = at(angle, .255, row * .010)
            for axis in range(3):
                for sign in ((0, 1) if axis < 2 else (1,)):
                    values = ((-1, 1), (-1, 1), (low, top))
                    others = [i for i in range(3) if i != axis]
                    ring = []
                    for p, q in ((0, 0), (1, 0), (1, 1), (0, 1)):
                        key = [None] * 3
                        key[axis], key[others[0]], key[others[1]] = values[axis][sign], values[others[0]][p], values[others[1]][q]
                        ring.append(corners[tuple(key)])
                    u = k / count / 2
                    kit.flat(ring, [sheets.patch_uv("knobs", min(u + p * .03, 1), .2 + .6 * q) for p, q in ((0, 0), (1, 0), (1, 1), (0, 1))], CHAIR,
                             1.15 if axis == 2 else .85, middle)
    # The rim ends where the tire begins. And the ring for the hands that nobody needs.
    kit.lathe([(.224, .016), (.208, .010), (.208, -.010), (.224, -.016)], center, out, sides, ("steel", 0, 1, .55, 1), sharp=50)
    if level < 2:
        ring = [at(2 * math.pi * k / sides, .212, .040) for k in range(sides)]
        loop(kit, ring, .0075, center + out * .040, ("frame", 0, 1, 0, 1), 6 if fine else 3)
        for k in range(6 if fine else 3):
            angle = 2 * math.pi * (k + .5) / (6 if fine else 3)
            kit.tube([at(angle, .214, .008), at(angle, .212, .040)], .005, ("steel", 0, .1, 0, 1), sides=4 if fine else 3)
    # Flat spokes that cross each other.
    count = (14, 8, 5)[level]
    for k in range(count):
        angle = 2 * math.pi * k / count
        slant = (.42 if k % 2 else -.42) if level == 0 else 0
        kit.tube([at(angle, .034, .018 if k % 2 else -.012), at(angle + slant * .6, .211, 0)], (.0052, .0062, .008)[level], ("steel", 0, .5, .3, 1),
                 sides=(5, 3, 3)[level], tone=1.1)
    cap(kit, center, out, turn, (16, 8, 6)[level], level)
    return kit


def cap(kit, center, out, turn, sides, level):
    """The hub, with its picture outside."""
    kit.lathe([(0, -.030), (.030, -.030), (.030, .026)] if level < 2 else [(.030, -.030), (.030, .026)], center, out, sides, ("steel", 0, 1, 0, 1), sharp=20)
    rings = ((.058, .026), (.052, .034), (.018, .040), (0, .040)) if level == 0 else ((.058, .026), (0, .038))
    for (r, h), (q, g) in zip(rings, rings[1:]):
        for k in range(sides):
            ring = []
            for j, s, d in ((k, r, h), (k + 1, r, h), (k + 1, q, g), (k, q, g)):
                c, n = around(j % sides, sides)
                way = turn @ (UP * n + AHEAD * c)
                ring.append((kit.vertex(center + way * s + out * d, out + way * (.35 if s > .02 else 0)), sheets.patch_uv("hub", .5 + .48 * c * s / .058, .5 + .48 * n * s / .058)))
            ring = ring[:3] if q == 0 else ring
            kit.face([one[0] for one in ring], [one[1] for one in ring], CHAIR)
    if level == 0:
        # Its back, towards the spokes.
        kit.flat([center + turn @ (UP * n + AHEAD * c) * .058 + out * .026 for c, n in (around(k, sides) for k in range(sides))],
                 [sheets.patch_uv("grip", .5 + .4 * c, .5 + .4 * n) for c, n in (around(k, sides) for k in range(sides))], CHAIR, .8, out=-out)


def loop(kit, points, radius, center, paint, sides):
    """A pipe that ends where it begins."""
    name, u0, u1, v0, v1 = paint
    count, rings = len(points), []
    for k in range(count + 1):
        p = points[k % count]
        away = (p - center).normalized()
        up = (points[(k + 1) % count] - points[k - 1 if k % count else count - 1]).cross(away).normalized()
        ring = []
        for j in range(sides + 1):
            c, n = around(j % sides, sides)
            way = away * c + up * n
            ring.append((kit.vertex(p + way * radius, way), kit.on(name, u0 + (u1 - u0) * k / count, v0 + (v1 - v0) * j / sides)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for j in range(sides):
            ring = [a[j], a[j + 1], b[j + 1], b[j]]
            kit.face([one[0] for one in ring], [one[1] for one in ring], CHAIR)


def fork(level, side):
    """It holds a small wheel, and turns to where the chair goes."""
    kit = Kit(level == 0)
    top = mirrored(FORK, side)
    axle = Vector((top.x, CASTER, top.z - TRAIL))
    if level == 0:
        kit.lathe([(0, -.010), (.017, -.010), (.017, .0), (.011, .004)], top + UP * -.065, UP, 10, ("steel", 0, 1, 0, 1), sharp=30)
        kit.tube([top + UP * -.066, top], .008, ("steel", 0, 1, 0, 1), sides=6)
    for x in (-1, 1):
        kit.tube([top + Vector((x * .006, -.070, 0)), top + Vector((x * .021, -.082, -.004)), axle + RIGHT * x * .021], .0065 if level == 0 else .008,
                 ("frame", 0, .4, 0, 1), sides=(6, 3, 3)[level])
    return kit


def caster(level, side):
    """A small wheel."""
    kit = Kit(level == 0)
    top = mirrored(FORK, side)
    center = Vector((top.x, CASTER, top.z - TRAIL))
    sides = (14, 8, 6)[level]
    outline = [(0, -.010), (.026, -.010), (.032, -.014), (.050, -.013), (CASTER, -.007), (CASTER, .007), (.050, .013), (.032, .014), (.026, .010), (0, .010)]
    if level == 0:
        kit.lathe(outline[2:-2], center, RIGHT, sides, ("knobs", 0, 1, .1, .9), sharp=40)
        kit.lathe(outline[:3], center, RIGHT, sides, ("steel", 0, 1, .5, 1))
        kit.lathe(outline[-3:], center, RIGHT, sides, ("steel", 0, 1, .5, 1))
    else:
        kit.lathe([(0, -.014), (CASTER, -.010), (CASTER, .010), (0, .014)], center, RIGHT, sides, ("knobs", 0, 1, .1, .9))
    return kit


def chair(level):
    """Everything that doesn't turn."""
    kit = Kit(level == 0)
    sides = (8, 5, 3)[level]
    pipe = ("frame", 0, 1, 0, 1)
    steps = (14, 6, 3)[level]
    for side in (-1, 1):
        # One long pipe: the back, along the seat, and down to the feet.
        back = curve([mirrored(p, side) for p in ((.150, .735, -.245), (.152, .60, -.222), (.155, .44, -.197), (.157, .375, -.172))], max(steps // 2, 1))
        seat = curve([mirrored(p, side) for p in ((.157, .375, -.172), (.158, .352, -.12), (.158, .352, .12), (.154, .335, .195), (.136, .24, .262), (.128, .150, .300))], steps)
        kit.tube([*back, *seat[1:]], .0125, pipe, sides=sides)
        if level == 0:
            kit.pillow(mirrored((.150, .738, -.2455), side), (.0155, .013, .0155), ("grip", 0, 1, 0, 1), 3, across=8, rows=4)
        # From the axle to the pipe, and the fork's sleeve.
        kit.tube([mirrored((.157, .352, -.10), side), mirrored((.165, AXLE.y, AXLE.z), side)], .011, pipe, sides=sides)
        if level < 2:
            kit.tube([mirrored((.157, .352, .05), side), mirrored((.160, .300, .0), side), mirrored((.165, AXLE.y, AXLE.z), side)], .009, pipe, sides=sides)
        top = mirrored(FORK, side)
        kit.tube([top + UP * -.055, top + UP * .030], .0155, pipe, sides=sides + 2 if level == 0 else sides)
        kit.tube([top + UP * .012, mirrored((.157, .350, .125), side)], .011, pipe, sides=sides)
        # The plate that keeps clothes away from the wheel, round above.
        high = [(-.185, .425), (-.15, .490), (-.07, .515), (.03, .485), (.105, .400), (.125, .362)]
        if level > 0:
            high = [high[0], high[2], high[4], high[5]] if level == 1 else [high[0], high[2], high[5]]
        rows = [[mirrored((.168, .355, z), side) for z, _ in high], [mirrored((.1735, .355 + (y - .355) * .6, z), side) for z, y in high], [mirrored((.170, y, z), side) for z, y in high]]
        flip = (0, 1) if side > 0 else (1, 0)
        sheet(kit, rows, ("guard", *flip, 0, 1), RIGHT * side, ("guard", *flip, 0, 1), material=CHAIR)
    # Across: the axle, below the knees and where the feet are.
    kit.tube([(-.215, AXLE.y, AXLE.z), (.215, AXLE.y, AXLE.z)], .0135, ("steel", 0, 1, 0, 1), sides=sides)
    if level < 2:
        kit.tube([(-.157, .345, .135), (.157, .345, .135)], .010, pipe, sides=sides)
        kit.tube([(-.152, .630, -.226), (-.08, .630, -.252), (.08, .630, -.252), (.152, .630, -.226)], .008, ("steel", 0, 1, 0, 1), sides=sides)
    step_plate(kit, level)
    # A thick cushion, lower where one sits.
    def dent(p):
        sits = math.exp(-((p.x / .11) ** 2 + ((p.z + .03) / .14) ** 2))
        return Vector((p.x, p.y - (.016 * sits if p.y > 0 else 0), p.z))
    kit.pillow((0, .388, .005), (.156, .034, .178), ("cushion", .02, .98, .02, .98), 7, dent=dent, across=28 if level == 0 else 16, rows=8 if level == 0 else 6,
               material=CHAIR, along=2)
    rest(kit, level)
    return kit


def step_plate(kit, level):
    """One plate for both feet, a little tilted."""
    a, b = Vector((0, .140, .250)), Vector((0, .152, .405))
    way, wide, thick = (b - a).normalized(), .132, .012
    up = way.cross(RIGHT)
    up = up if up.y > 0 else -up
    ring = [(-wide, 0), (wide, 0), (wide, .115), (wide * .72, .156), (-wide * .72, .156), (-wide, .115)]
    points = [a + RIGHT * x + way * z for x, z in ring]
    uvs = [sheets.patch_uv("step", .5 + x / .30, .06 + z / .17) for x, z in ring]
    middle = sum(points, Vector()) / len(points)
    kit.flat(points, uvs, CHAIR, 1.05, out=up)
    kit.flat([p - up * thick for p in points], uvs, CHAIR, .7, out=-up)
    for k in range(len(points)):
        p, q = points[k], points[(k + 1) % len(points)]
        kit.flat([p, q, q - up * thick, p - up * thick], [sheets.patch_uv("steel", x, y) for x, y in ((0, 1), (.3, 1), (.3, .6), (0, .6))], CHAIR, 1, middle - up * thick / 2)


def rest(kit, level):
    """Padded leather between both pipes of the back. What the others see most is its outside."""
    rows, columns = ((7, 9), (4, 5), (2, 3))[level]
    for outside in (True, False):
        grid = []
        for i in range(rows):
            t = i / (rows - 1)
            y = .445 + .295 * t
            z = -.198 - .047 * t
            line = []
            for j in range(columns):
                s = 2 * j / (columns - 1) - 1
                edge = (1 - abs(s) ** 4) * (1 - abs(2 * t - 1) ** 5)
                # Hollow like a back, and padded on both sides.
                deep = z - .024 * (1 - s * s) + (-.016 if outside else .016) * edge
                # The corners above are round.
                top = .020 * max(abs(s) - .55, 0) / .45 * t ** 4
                line.append(Vector((s * .168, y - top, deep)))
            grid.append(line)
        # It looks at whoever is behind, who has its left on the right.
        sheet(kit, grid, ("backrest", 1, 0, .0, 1) if outside else ("cushion", .02, .98, .02, .98), -AHEAD if outside else AHEAD, material=CHAIR)


# ---------------------------------------------------------------- skeleton

def skeleton():
    obj = bpy.data.objects.new(SKELETON, bpy.data.armatures.new(SKELETON))
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, at, parent=None, way=UP):
        made = obj.data.edit_bones.new(name)
        made.head, made.tail = to_blender(at), to_blender(Vector(at) + way * .08)
        if parent:
            made.parent = obj.data.edit_bones[parent]

    bone("Chair", (0, 0, 0))
    for name, side in (("Left", -1), ("Right", 1)):
        bone(name + "Wheel", mirrored(AXLE, side), "Chair")
        bone(name + "Fork", mirrored(FORK, side), "Chair")
        bone(name + "Caster", (FORK.x * side, CASTER, FORK.z - TRAIL), name + "Fork")
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.show_in_front = True
    return obj


def make(level, bones):
    """Every part gets its shade alone, so a wheel has no dark side that turns with it."""
    parts = [("Chair", chair(level), .5)]
    for name, side in (("Left", -1), ("Right", 1)):
        parts += [(name + "Wheel", wheel(level, side), .12), (name + "Fork", fork(level, side), .12), (name + "Caster", caster(level, side), .10)]
    made = []
    for bone, kit, far in parts:
        obj = kit.finish(bone, looks.material, None, far, .5, floor=False)
        obj.vertex_groups.new(name=bone).add(range(len(obj.data.vertices)), 1, "REPLACE")
        made.append(obj)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in made:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.object.join()
    obj = made[0]
    obj.name = obj.data.name = f"Wheelchair_LOD{level}"
    obj["made"] = "ArtSource/Wheelchair/build_wheelchair.py"
    obj.parent = bones
    obj.modifiers.new("Skeleton", "ARMATURE").object = bones
    return obj


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    path = os.path.join(ROOT, "Assets", "Meshes", "Interactables", "Wheelchair.blend")
    folder = arguments[arguments.index("--render") + 1] if "--render" in arguments else None
    if folder is None and os.path.exists(path) and "--force" not in arguments:
        print("KEPT", path)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bones = skeleton()
    made = [make(level, bones) for level in range(3)]
    print("MADE Wheelchair", [looks.triangles(obj) for obj in made], "triangles", [round(x, 2) for x in made[0].dimensions])
    for number, obj in enumerate(made):
        obj.hide_set(number > 0)
        obj.hide_render = number > 0
    if folder:
        looks.render(folder, "Wheelchair", made[:1], (32, 90, 212), 14)
        for number in (1, 2):
            for obj in made:
                obj.hide_render = obj is not made[number]
            looks.shoot(os.path.join(folder, f"Wheelchair-LOD{number}.png"), (-1.1, -1.7, .9), (0, 0, .35), 50)
    else:
        looks.save(path)


main()
