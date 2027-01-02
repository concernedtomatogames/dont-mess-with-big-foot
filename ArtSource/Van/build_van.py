"""Makes Van.blend: the photographers' van from the seventies, a single mesh with two levels of detail. Its body is the outline of
shape.py, from side to side, with round edges. paint_van.py draws nearly everything on it, and only what stands out has a shape.
Its skeleton only turns its wheels. VanWheels.cs moves them.

Run headless from the repository root, after paint_van.py:
  blender -b --factory-startup -P ArtSource/Van/build_van.py -- [--force] [--render FOLDER]

It never replaces a file that it already made unless --force says so, because it is meant to be edited by hand.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Things"), os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import looks  # noqa: E402
import sheets  # noqa: E402
import shape  # noqa: E402
from kit import Kit, clamp, to_blender  # noqa: E402
from things import AHEAD, RIGHT, UP, around, sheet  # noqa: E402

VAN = "Autumn_Van"
CAMBER = .045       # how much the roof and the front bulge in the middle
SKELETON = "VanSkeleton"
OUTER, WIDE = .975, .25     # the outer side of a wheel, from the middle of the van, and how wide it is
# The bone of each wheel, its side and its axle.
WHEELS = [(front + name, side, z) for front, z in zip(("Front", "Back"), shape.WHEELS) for name, side in (("Left", -1), ("Right", 1))]


def project(name, p):
    """The place of a point on one of the four pictures of the van."""
    a, b = {"side": (p.z, p.y), "top": (p.z, abs(p.x)), "front": (p.x, p.y), "back": (p.x, p.y)}[name]
    return shape.place_uv(name, a, b)


def quad(kit, ring, uvs):
    """A face from (point, normal) pairs."""
    kit.face([kit.vertex(p, n) for p, n in ring], uvs, VAN)


def picture(kit, center, across, up, wide, high, patch, round_=0, turned=1):
    """A flat picture on something, a rectangle or a disc."""
    out = Vector(across).cross(Vector(up))
    across, up = Vector(across).normalized(), Vector(up).normalized()
    places = [around(k, round_, .5) for k in range(round_)] if round_ else [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    kit.flat([Vector(center) + across * a * wide / 2 + up * b * high / 2 for a, b in places], [sheets.patch_uv(patch, .5 + turned * a / 2, .5 + b / 2) for a, b in places],
             VAN, 1.1, out=out)


def box(kit, center, across, up, size, patch, front=None):
    """A box with the same patch on every side, or with another one in front. size is wide, high and deep."""
    center, across, up = Vector(center), Vector(across).normalized(), Vector(up).normalized()
    out = across.cross(up)
    axes = (across, up, out)
    for axis in range(3):
        for sign in (-1, 1):
            way = axes[axis] * sign
            a, b = [k for k in range(3) if k != axis]
            points = [center + way * size[axis] / 2 + axes[a] * p * size[a] / 2 + axes[b] * q * size[b] / 2 for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            name = front if front and axis == 2 and sign > 0 else patch
            # Whoever looks at its front has the other right hand.
            places = ((.98, .02), (.02, .02), (.02, .98), (.98, .98)) if name == front else ((.02, .02), (.98, .02), (.98, .98), (.02, .98))
            kit.flat(points, [sheets.patch_uv(name, u, v) for u, v in places], VAN, 1.05, out=way)


def sweep(kit, path, profile, paint, closed=False):
    """A profile of (out, height) along a path of (x, z) on the ground, like a bumper."""
    name, u0, u1, v0, v1 = paint
    path = [Vector((x, 0, z)) for x, z in path]
    lengths, heights = [0.0], [0.0]
    for a, b in zip(path, path[1:]):
        lengths.append(lengths[-1] + (b - a).length)
    for a, b in zip(profile, profile[1:]):
        heights.append(heights[-1] + math.dist(a, b))
    outs = []
    for i in range(len(path)):
        way = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        outs.append(Vector((way.z, 0, -way.x)))
    middle = sum(path, Vector()) / len(path)
    sign = 1 if outs[len(outs) // 2].dot(path[len(path) // 2] - middle) > 0 else -1
    outs = [o * sign for o in outs]
    for j in range(len(profile) - 1):
        (a, low), (b, high) = profile[j], profile[j + 1]
        slope = Vector((high - low, a - b)).normalized()
        rows = []
        for i, point in enumerate(path):
            normal = outs[i] * slope.x + UP * slope.y
            u = u0 + (u1 - u0) * lengths[i] / lengths[-1]
            rows.append([((point + outs[i] * o + UP * h), normal, sheets.patch_uv(name, u, v0 + (v1 - v0) * heights[j + e] / heights[-1])) for e, (o, h) in enumerate(((a, low), (b, high)))])
        for first, second in zip(rows, rows[1:]):
            ring = [first[0], second[0], second[1], first[1]]
            quad(kit, [(p, n) for p, n, _ in ring], [uv for _, _, uv in ring])
    for i, sign in ((0, -1), (-1, 1)):
        way = (path[i] - path[1 if i == 0 else -2]).normalized()
        kit.flat([path[i] + outs[i] * o + UP * h for o, h in profile], [sheets.patch_uv(name, u0, v0 + (v1 - v0) * h / heights[-1]) for h in heights], VAN, 1, out=way)


# ---------------------------------------------------------------- the body

def outline(fine):
    """The side view with the looks of each of its segments, and which picture it takes."""
    points = [Vector(p) for p in shape.OUTLINE]
    if not fine:
        points = [points[k] for k in (0, 2, 4, 5, 8, 10, 12, 15, 17, 19, 21)]
    return points


def picture_of(a, b):
    middle = (a + b) / 2
    out = Vector((b - a).yx * 1)
    out = Vector((out.x, -out.y))
    if out.x == 0 and out.y == 0:
        return "top"
    if middle.x < -2.3 and middle.y < 2.13:
        return "back"
    if middle.x > 2.77 or 1.43 <= middle.y and middle.x > 1.5:
        return "front"
    return "top"


def body(kit):
    points = outline(kit.fine)
    count = len(points)
    steps = []
    for a, b in zip(points, points[1:]):
        way = (b - a).normalized()
        steps.append(Vector((way.y, -way.x)))       # away from the van, because the outline goes up in front and then back
    turns = (0, 30, 60, 90) if kit.fine else (0, 45, 90)
    columns = (-1, -.5, 0, .5, 1) if kit.fine else (-1, 0, 1)

    def inset(k):
        near = [steps[j] for j in (k - 1, k) if 0 <= j < count - 1]
        out = sum(near, Vector((0, 0))).normalized()
        if k in (0, count - 1):
            return Vector((math.copysign(1, out.x), 0))
        return out / max(out.dot(near[0]), .6)

    insets = [inset(k) for k in range(count)]

    def at(k, turn, side):
        """A point of the round edge: 0 is the outline and 90 the side of the van."""
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        flat = points[k] - insets[k] * shape.ROUND * (1 - c)
        return Vector((side * (shape.half_width(flat.y) - shape.ROUND * (1 - s)), flat.y, flat.x))

    def normal(k, segment, turn, side):
        near = [steps[j] for j in (k - 1, k) if 0 <= j < count - 1]
        flat = steps[segment]
        if len(near) == 2 and near[0].dot(near[1]) > math.cos(math.radians(38)):
            flat = (near[0] + near[1]).normalized()
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        return Vector((side * s, flat.y * c, flat.x * c))

    for segment in range(count - 1):
        name = picture_of(points[segment], points[segment + 1])
        # From one side to the other.
        rows = []
        for k in (segment, segment + 1):
            wide = shape.half_width(points[k].y) - shape.ROUND
            out = normal(k, segment, 0, 1)
            bulge = CAMBER if 0 < k < count - 1 else CAMBER * .6
            rows.append([(Vector((t * wide, points[k].y, points[k].x)) + out * bulge * (1 - t * t),
                          (out + RIGHT * t * .12).normalized()) for t in columns])
        for j in range(len(columns) - 1):
            ring = [rows[0][j], rows[0][j + 1], rows[1][j + 1], rows[1][j]]
            quad(kit, ring, [project(name, p) for p, _ in ring])
        for side in (-1, 1):
            for low, high in zip(turns, turns[1:]):
                ring = [(at(k, t, side), normal(k, segment, t, side)) for k, t in ((segment, low), (segment, high), (segment + 1, high), (segment + 1, low))]
                part = "side" if low + high >= 90 and name != "front" or low >= 60 else name
                quad(kit, ring, [project(part, p) for p, _ in ring])

    # The sides, with the arches of the wheels cut out, and a bend at each of their heights.
    border = [Vector((at(k, 90, 1).z, at(k, 90, 1).y)) for k in range(count)]
    under = []
    for wheel in reversed(shape.WHEELS):
        start = math.asin((points[0].y - shape.AXLE) / shape.ARCH)
        arcs = 12 if kit.fine else 6
        for k in range(arcs + 1):
            angle = math.pi - start - (math.pi - 2 * start) * k / arcs
            under.append(Vector((wheel + shape.ARCH * math.cos(angle), shape.AXLE + shape.ARCH * math.sin(angle))))
    mesh = bmesh.new()
    corners = [mesh.verts.new((z, y, 0)) for z, y in border + under]
    for three in tessellate_polygon([[v.co for v in corners]]):
        mesh.faces.new([corners[k] for k in three])
    for high in (.60, .95, 1.25, 1.55) if kit.fine else (.95, 1.55):
        bmesh.ops.bisect_plane(mesh, geom=mesh.verts[:] + mesh.edges[:] + mesh.faces[:], plane_co=(0, high, 0), plane_no=(0, 1, 0), dist=1e-4)
    bmesh.ops.triangulate(mesh, faces=mesh.faces[:])
    for side in (-1, 1):
        for face in mesh.faces:
            ring = []
            for v in face.verts:
                z, y = v.co.x, v.co.y
                lean = (shape.half_width(y + .05) - shape.half_width(y - .05)) / .1
                ring.append((Vector((side * shape.half_width(y), y, z)), Vector((side, -lean, 0)).normalized()))
            quad(kit, ring, [project("side", p) for p, _ in ring])
    mesh.free()

    # Dark below and inside the arches.
    chain = [border[-1]] + under + [border[0]]
    for a, b in zip(chain, chain[1:]):
        wide = [shape.half_width(p.y) for p in (a, b)]
        way = b - a
        out = Vector((0, -way.x, way.y))
        corners = [Vector((-wide[0], a.y, a.x)), Vector((wide[0], a.y, a.x)), Vector((wide[1], b.y, b.x)), Vector((-wide[1], b.y, b.x))]
        kit.flat(corners, [sheets.patch_uv("under", u, v) for u, v in ((0, 0), (1, 0), (1, .3), (0, .3))], VAN, .6, out=out)
    # A wall behind each wheel, or the forest shows through the van.
    for side in (-1, 1):
        for z in shape.WHEELS:
            ring = [around(k, 12) for k in range(7)]
            kit.flat([(side * .62, shape.AXLE + (shape.ARCH + .01) * s, z + (shape.ARCH + .01) * c) for c, s in ring], [sheets.patch_uv("under", .5 + .4 * c, .1 + .8 * s) for c, s in ring],
                     VAN, .5, out=RIGHT * side)
    # Lips around the arches.
    for side in (-1, 1):
        for wheel in shape.WHEELS:
            arcs = 12 if kit.fine else 6
            rows = []
            for k in range(arcs + 1):
                angle = math.pi * (1 - k / arcs)
                c, s = math.cos(angle), math.sin(angle)
                row = []
                for r, more, a, b in ((-.012, .062, -1, .2), (.018, .075, .1, 1), (.075, .055, .7, .7), (.120, -.01, .9, .3)):
                    y = shape.AXLE + (shape.ARCH + r) * s
                    p = Vector((side * (shape.half_width(y) + more), y, wheel + (shape.ARCH + r) * c))
                    row.append((p, Vector((side * b, s * a, c * a)).normalized()))
                rows.append(row)
            for k in range(arcs):
                quad(kit, [(rows[k][0][0] - RIGHT * side * .075, -rows[k][1][1]), rows[k][0], rows[k + 1][0], (rows[k + 1][0][0] - RIGHT * side * .075, -rows[k + 1][1][1])],
                     [sheets.patch_uv("under", u, v) for u, v in ((0, 0), (0, 1), (.2, 1), (.2, 0))])
                for j in range(3):
                    ring = [rows[k][j], rows[k][j + 1], rows[k + 1][j + 1], rows[k + 1][j]]
                    quad(kit, ring, [sheets.patch_uv("coat", u / arcs, .1 + .25 * v) for u, v in ((k, j), (k, j + 1), (k + 1, j + 1), (k + 1, j))])


# ---------------------------------------------------------------- what stands out

def front_z(x):
    return 2.90 + CAMBER * (1 - (x / .85) ** 2)


def wheel(kit, side, z):
    sides = 20 if kit.fine else 10
    center = Vector((side * OUTER, shape.AXLE, z))
    out = RIGHT * side
    # The face: the tire bulges, and the rim lies deep in it with its middle a little out.
    rings = [(1.0, -.035), (.93, .0), (.70, .006), (.645, -.012), (.56, -.045), (.20, -.030), (.0, -.012)] if kit.fine else [(1.0, -.02), (.66, .004), (.0, -.03)]
    for (r, h), (q, g) in zip(rings, rings[1:]):
        slope = Vector((g - h, r - q)).normalized() if r > q else Vector((0, 1))
        slope = Vector(((g - h), (r - q) * shape.TIRE)).normalized()
        for k in range(sides):
            ring = []
            for j, (s, d) in ((k, (r, h)), (k + 1, (r, h)), (k + 1, (q, g)), (k, (q, g))):
                c, n = around(j % sides, sides)
                way = UP * n + AHEAD * c
                ring.append((center + way * shape.TIRE * s + out * d, (out * slope.y + way * slope.x).normalized(), sheets.patch_uv("wheel", .5 + .485 * c * s * side, .5 + .485 * n * s)))
            if q == 0:
                ring = ring[:3]
            quad(kit, [(p, n) for p, n, _ in ring], [uv for _, _, uv in ring])
    start = -.035 if kit.fine else -.02
    for k in range(sides):
        ring = []
        for j, h in ((k, start), (k + 1, start), (k + 1, -WIDE), (k, -WIDE)):
            c, n = around(j % sides, sides)
            way = UP * n + AHEAD * c
            ring.append((center + way * shape.TIRE + out * h, way))
        quad(kit, ring, [sheets.patch_uv("tread", u / sides, v) for u, v in ((k, 0), (k + 1, 0), (k + 1, 1), (k, 1))])


def face(kit):
    """Grille, lights and bumper."""
    for x in (-1, 1):
        # Square chrome around the round lights.
        center = Vector((x * .775, .885, front_z(.775) + .012))
        box(kit, center, RIGHT, UP, (.265, .275, .06), "chrome")
        if kit.fine:
            kit.lathe([(.118, 0), (.114, .030), (.098, .034), (.094, .016)], center + AHEAD * .028, AHEAD, 16, ("chrome", 0, 1, 0, 1))
        picture(kit, center + AHEAD * (.046 if kit.fine else .034), RIGHT, UP, .196, .196, "headlight", 16 if kit.fine else 8)
        box(kit, (x * .52, .885, front_z(.52) + .008), RIGHT, UP, (.21, .070, .035), "amber")
        box(kit, (x * (shape.half_width(.87) + .004), .87, 2.56), AHEAD * -x, UP, (.13, .05, .02), "amber")
    count = 6 if kit.fine else 2
    for y, r in ((.685, .016), (.825, .010), (.945, .010), (1.085, .016)):
        kit.tube([((2 * k / count - 1) * .935, y, front_z((2 * k / count - 1) * .90) + .012) for k in range(count + 1)], r, ("chrome", 0, 1, 0, 1), sides=6 if kit.fine else 3)
    for x in (-1, 1):
        kit.tube([(x * .935, .68, front_z(.90) + .010), (x * .935, 1.09, front_z(.90) + .010)], .016, ("chrome", 0, 1, 0, 1), sides=6 if kit.fine else 3)
    path = [(-1.045, 2.60), (-1.045, 2.84), (-.97, 2.945), (-.60, 2.985), (0, 3.0), (.60, 2.985), (.97, 2.945), (1.045, 2.84), (1.045, 2.60)]
    if not kit.fine:
        path = [path[k] for k in (0, 1, 2, 4, 6, 7, 8)]
    sweep(kit, path, [(-.05, .485), (.030, .475), (.046, .560), (.050, .625), (.030, .660), (-.06, .668)], ("chrome", 0, 1, 0, 1))
    sweep(kit, [(x * .93, z - .03) for x, z in path], [(-.02, .270), (.055, .250), (.060, .275), (.015, .400), (.0, .500)], ("coat", 0, 1, 0, .9))
    sweep(kit, [(x, -z + .38) for x, z in path], [(-.05, .485), (.030, .475), (.046, .560), (.050, .625), (.030, .660), (-.06, .668)], ("chrome", 0, 1, 0, 1))
    box(kit, (0, .560, 3.050), RIGHT, UP, (.33, .165, .012), "trim", "plate")
    box(kit, (.45, .80, -2.55 - CAMBER * .75), -RIGHT, UP, (.33, .165, .012), "trim", "plate")
    for x in (-1, 1):
        box(kit, (x * .905, 1.0, -2.545), -RIGHT, UP, (.085, .235, .05), "chrome")
        box(kit, (x * .905, .975, -2.560), -RIGHT, UP, (.066, .150, .05), "tail")
        box(kit, (x * .905, 1.080, -2.560), -RIGHT, UP, (.066, .050, .05), "headlight")


def on_windshield(x, t, away):
    """A place on the windshield, t of the way up."""
    a, b = Vector(shape.OUTLINE[8]), Vector(shape.OUTLINE[10])
    way = (b - a).normalized()
    p = a.lerp(b, t) + Vector((way.y, -way.x)) * (CAMBER * (1 - (x / .78) ** 2) + away)
    return Vector((x, p.y, p.x))


def details(kit):
    # The visor over the windshield.
    wide = 9 if kit.fine else 5
    rows = []
    for z, y, half in ((1.42, 2.205, .74), (1.72, 2.175, .84), (1.90, 2.085, .88), (1.925, 2.045, .88)):
        rows.append([Vector((t * half, y + CAMBER * (1 - t * t) - .060 * abs(t) ** 5, z - .58 * (z - 1.42) * abs(t) ** 4)) for t in (2 * k / (wide - 1) - 1 for k in range(wide))])
    sheet(kit, rows, ("coat", 0, 1, 0, 1), UP, ("trim", 0, 1, .3, .6), material=VAN)
    # The scoop on the hood.
    def hood(x, z, up=0.0):
        return Vector((x, 1.21 + (2.78 - z) * .22 / .68 + CAMBER * (1 - (x / .85) ** 2) * .95 + up, z))
    low = [hood(-.15, 2.32), hood(.15, 2.32), hood(.24, 2.66), hood(-.24, 2.66)]
    high = [hood(-.12, 2.34, .012), hood(.12, 2.34, .012), hood(.19, 2.62, .100), hood(-.19, 2.62, .100)]
    middle = sum(low, Vector()) / 4 - UP * .05
    uv = [sheets.patch_uv("trim", *p) for p in ((.1, .5), (.9, .5), (.9, .95), (.1, .95))]
    kit.flat(high, uv, VAN, 1.1, middle)
    for k in range(4):
        n = (k + 1) % 4
        kit.flat([low[k], low[n], high[n], high[k]], uv, VAN, .45 if k == 2 else 1.0, middle)
    # Its mouth.
    kit.flat([hood(-.19, 2.657, .012), hood(.19, 2.657, .012), hood(.165, 2.632, .080), hood(-.165, 2.632, .080)], [sheets.patch_uv("under", *p) for p in ((.1, .1), (.3, .1), (.3, .2), (.1, .2))], VAN, .25, middle)
    for side in (-1, 1):
        # Exhausts.
        x = side * 1.035
        points = [(x - side * .16, .36, 1.50), (x, .30, 1.30), (x, .285, 1.02), (x, .285, .55), (x, .285, .08), (x, .285, -.40), (x + side * .03, .285, -.88)]
        kit.tube(points, [.045, .050, .066, .066, .066, .066, .060], ("pipe", 0, 1, 0, 1), sides=10 if kit.fine else 5)
        # Mirrors on two thin arms, as tall as a hand.
        root, at = Vector((side * .955, 1.42, 1.80)), Vector((side * 1.175, 1.60, 1.84))
        box(kit, at, -RIGHT * side, UP, (.20, .27, .055), "chrome")
        picture(kit, at - AHEAD * .0285, -RIGHT, UP, .18, .25, "mirror")
        kit.tube([root, root + Vector((side * .13, -.02, .035)), at + Vector((0, -.06, .035))], .011, ("chrome", 0, .3, 0, 1), sides=5 if kit.fine else 3)
        if kit.fine:
            kit.tube([root - UP * .22, root + Vector((side * .17, -.16, .04)), at + Vector((0, -.10, .035))], .009, ("chrome", 0, .3, 0, 1), sides=5)
            for z, y in ((1.13, 1.30), (.82, 1.30)):
                x = side * (shape.half_width(y) + .022)
                kit.tube([(x - side * .03, y, z - .075), (x, y, z - .06), (x, y, z + .06), (x - side * .03, y, z + .075)], .0105, ("chrome", 0, .3, 0, 1), sides=5)
            kit.lathe([(.055, 0), (.052, .014), (0, .018)], Vector((side * shape.half_width(.86), .86, -2.18)), RIGHT * side, 12, ("chrome", 0, 1, 0, 1))
            # Wipers.
            pivot = on_windshield(side * .30 + .10, -.02, .010)
            tip = on_windshield(side * .30 - .16, .16, .012)
            kit.tube([pivot, pivot.lerp(tip, .5) + Vector((0, .012, .016)), tip], .007, ("trim", 0, 1, .6, 1), sides=4)
            kit.tube([on_windshield(side * .30 - .36, .08, .010), on_windshield(side * .30 + .05, .25, .010)], .006, ("trim", 0, 1, .2, .6), sides=4)
        # Mud flaps.
        y, z = .30, shape.WHEELS[1] - shape.ARCH - .03
        kit.flat([(side * .76, .15, z), (side * 1.0, .15, z), (side * 1.0, .44, z + .02), (side * .76, .44, z + .02)], [sheets.patch_uv("trim", *p) for p in ((0, 0), (1, 0), (1, .6), (0, .6))], VAN, .9, out=-AHEAD)
        kit.flat([(side * .76, .15, z), (side * 1.0, .15, z), (side * 1.0, .44, z + .02), (side * .76, .44, z + .02)], [sheets.patch_uv("trim", *p) for p in ((0, 0), (1, 0), (1, .6), (0, .6))], VAN, .7, out=AHEAD)
        # The feet of the wing.
        box(kit, (side * .56, 2.265, -2.12), RIGHT, UP, (.03, .13, .10), "trim")
    # A black wing behind, because this van is very fast.
    rows = [[Vector((t * .84, y - .035 * t * t, z)) for t in ((-1, -.5, 0, .5, 1) if kit.fine else (-1, 0, 1))] for z, y in ((-1.98, 2.325), (-2.06, 2.345), (-2.30, 2.375))]
    sheet(kit, rows, ("trim", 0, 1, 1, .2), UP, ("trim", 0, 1, 0, .4), material=VAN)
    if kit.fine:
        # An antenna for the radio, with a ball so that nobody loses the van.
        kit.tube([(.66, 2.16, 1.18), (.67, 2.50, 1.08), (.69, 2.78, .92)], [.008, .005, .003], ("trim", 0, 1, .5, 1), sides=4)
        kit.pillow((.69, 2.80, .91), (.028, .028, .028), ("amber", .2, .5, .3, .8), 2, across=8, rows=6)


def skeleton():
    obj = bpy.data.objects.new(SKELETON, bpy.data.armatures.new(SKELETON))
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, at, parent=None):
        made = obj.data.edit_bones.new(name)
        made.head, made.tail = to_blender(Vector(at)), to_blender(Vector(at) + UP * .2)
        if parent:
            made.parent = obj.data.edit_bones[parent]

    bone("Body", (0, 0, 0))
    for name, side, z in WHEELS:
        bone(name, (side * (OUTER - WIDE / 2), shape.AXLE, z), "Body")
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.show_in_front = True
    return obj


def make(number, bones):
    """Every wheel gets its shade alone, or the dark of the arch would turn with it."""
    fine = number == 0
    kit = Kit(fine)
    body(kit)
    face(kit)
    details(kit)
    made = [kit.finish("Body", looks.material, None, .8, .42)]
    for name, side, z in WHEELS:
        kit = Kit(fine)
        wheel(kit, side, z)
        made.append(kit.finish(name, looks.material, None, .12, .5, floor=False))
    for obj in made:
        obj.vertex_groups.new(name=obj.name).add(range(len(obj.data.vertices)), 1, "REPLACE")
    bpy.ops.object.select_all(action="DESELECT")
    for obj in made:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.object.join()
    obj = made[0]
    obj.name = obj.data.name = f"Van_LOD{number}"
    obj["made"] = "ArtSource/Van/build_van.py"
    obj.parent = bones
    obj.modifiers.new("Skeleton", "ARMATURE").object = bones
    return obj


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    path = os.path.join(ROOT, "Assets", "Meshes", "Van.blend")
    folder = arguments[arguments.index("--render") + 1] if "--render" in arguments else None
    if folder is None and os.path.exists(path) and "--force" not in arguments:
        print("KEPT", path)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bones = skeleton()
    made = [make(number, bones) for number in (0, 1)]
    print("MADE Van", [looks.triangles(obj) for obj in made], "triangles", [round(x, 2) for x in made[0].dimensions])
    for number, obj in enumerate(made):
        obj.hide_set(number > 0)
        obj.hide_render = number > 0
    if folder:
        looks.render(folder, "Van", made[:1], (32, 90, 212), 14)
        looks.shoot(os.path.join(folder, "Van-3.png"), (-3.4, -6.4, 1.62), (-.05, -.75, 1.0), 42)
        looks.shoot(os.path.join(folder, "Van-5.png"), (-4.2, .4, 1.0), (-.9, 1.3, .6), 50)
        made[0].hide_render, made[1].hide_render = True, False
        looks.shoot(os.path.join(folder, "Van-4.png"), (-3.4, -6.4, 1.62), (-.05, -.75, 1.0), 42)
    else:
        looks.save(path)


main()
