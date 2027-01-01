"""Makes the outfits, Hat.blend and Gardener.blend, each one a single mesh on the same skeleton as the Adventurer, so they move with
any photographer. The apron lies on his real body and the gloves are his own hands, a little bigger.

Run headless from the repository root, after paint_things.py:
  blender -b Assets/Meshes/Characters/Photographer/Adventurer.blend -P ArtSource/Outfits/build_outfits.py -- [NAME ...] [--force] [--render FOLDER]

It never replaces a file that it already made unless --force says so, because they are meant to be edited by hand.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE]
import outfits  # noqa: E402
import looks  # noqa: E402
import sheets  # noqa: E402
from kit import Kit, clamp, smooth  # noqa: E402
from things import AHEAD, THINGS, UP, sheet  # noqa: E402

FOLDER = os.path.abspath(os.path.join(HERE, "..", "..", "Assets", "Meshes", "Characters", "Photographer"))
AWAY = .011         # how far the apron is from his clothes


def unity(p):
    return Vector((-p[0], p[2], -p[1]))


class Body:
    """The Adventurer, to dress him."""

    def __init__(self):
        self.mesh = bpy.data.objects["Adventurer_LOD0"]
        self.names = {g.index: g.name for g in self.mesh.vertex_groups}
        points = [unity(v.co) for v in self.mesh.data.vertices]
        part = {g.index for g in self.mesh.vertex_groups if g.name in ("Part_Body", "Part_Leg_L", "Part_Leg_R")}
        own = {v.index for v in self.mesh.data.vertices if any(g.group in part and g.weight > .5 for g in v.groups)}
        self.tree = BVHTree.FromPolygons(points, [tuple(f.vertices) for f in self.mesh.data.polygons if all(i in own for i in f.vertices)])

    def around(self, angle, y, away=AWAY):
        """The surface of his clothes at a height. The angle 0 is in front and grows to his left."""
        way = Vector((-math.sin(angle), 0, math.cos(angle)))
        hit = self.tree.ray_cast(Vector((0, y, 0)) + way, -way, 1)[0]
        return (hit if hit else Vector((0, y, 0)) + way * .14) + way * away

    def weights(self, index, mesh):
        names = {g.index: g.name for g in mesh.vertex_groups}
        return {names[g.group]: g.weight for g in mesh.data.vertices[index].groups if not names[g.group].startswith("Part_") and g.weight > .001}


def spine(p):
    """The bones that move a piece of the apron."""
    low, high = smooth(.66, .76, p.y), smooth(.80, .95, p.y)
    weights = {"Hips": 1 - low, "Spine": low * (1 - high), "Spine2": low * high}
    # Below the belt it follows both legs, and in the middle a little of each.
    leg = .75 * smooth(.62, .40, p.y)
    left = smooth(.09, -.09, p.x)
    weights = {name: w * (1 - leg) for name, w in weights.items()}
    weights["LeftUpLeg"], weights["RightUpLeg"] = leg * left, leg * (1 - left)
    return {name: w for name, w in weights.items() if w > .001}


def apron(kit, body):
    # The bib, and the skirt that hangs from his belt.
    rows = []
    for y, half in ((1.045, .50), (.97, .62), (.88, .78), (.79, .95), (.70, 1.15)):
        rows.append([body.around(half * t, y, AWAY + .004) for t in (-1, -.6, -.2, .2, .6, 1)])
    sheet(kit, rows[::-1], ("canvas", 0, 1, .45, 1), AHEAD, ("canvas", .1, .9, .5, .9))
    rows = []
    for y, more in ((.700, .002), (.60, .010), (.49, .022), (.37, .036)):
        line = []
        for t in (-1, -.66, -.33, 0, .33, .66, 1):
            angle = 1.35 * t
            # Out over the widest place above, like cloth does.
            p = max((body.around(angle, high, 0) for high in (.58, .62, .66, .70)), key=lambda q: Vector((q.x, 0, q.z)).length)
            way = Vector((-math.sin(angle), 0, math.cos(angle)))
            fold = .006 * math.cos(t * 9.4) * smooth(.66, .40, y)
            line.append(Vector((p.x, y + .030 * t * t * smooth(.70, .37, y), p.z)) + way * (AWAY + more + fold))
        rows.append(line)
    sheet(kit, rows[::-1], ("canvas", 0, 1, 0, .5), AHEAD, ("canvas", .1, .9, .1, .45))
    # The pocket on his belly, where he keeps a carrot and a small shovel.
    rows = []
    for y, more in ((.60, .034), (.67, .030), (.735, .040)):
        line = []
        for t in (-1, -.5, 0, .5, 1):
            angle = .62 * t
            edge = 1 if abs(t) < 1 else .35
            line.append(body.around(angle, max(y, .625), AWAY + more * edge))
            line[-1].y = y
        rows.append(line)
    sheet(kit, rows, ("leather", 0, 1, 0, 1), AHEAD, ("leather", .2, .8, .2, .8))
    root = body.around(-.22, .72, AWAY + .022)
    kit.lathe([(.002, -.07), (.013, -.01), (.018, .030), (.012, .044), (0, .046)], root, (.12, 1, .10), 6, ("carrot", 0, 1, 0, 1))
    for k, (x, z) in enumerate(((-.03, .0), (.02, .02), (.0, -.02))):
        top = root + Vector((.006, .042, .004))
        sheet(kit, [[top - Vector((.005, 0, 0)), top + Vector((.005, 0, 0))], [top + Vector((x * .6 - .012, .030, z * .6)), top + Vector((x * .6 + .012, .030, z * .6))],
                    [top + Vector((x - .003, .062, z)), top + Vector((x + .003, .062, z))]], ("leafLight", 0, 1, 0, 1), AHEAD, ("leaf", 0, 1, 0, 1))
    root = body.around(.24, .74, AWAY + .022)
    kit.tube([root - UP * .03, root + Vector((-.006, .035, .004)), root + Vector((-.010, .075, .006))], [.008, .010, .012], ("cardboard", 0, 1, 0, .3), sides=6)
    # The belt, with a bow behind, and the straps that go under his collar.
    count = 16
    belt = [[body.around(2 * math.pi * k / count, y, AWAY + .008) for k in range(count + 1)] for y in (.685, .715)]
    sheet(kit, belt, ("leather", .15, .85, .15, .5), body.around(math.pi, .7) - Vector((0, .7, 0)))
    knot = body.around(math.pi, .70, AWAY + .014)
    for side in (-1, 1):
        for end, wide in (((side * .070, .020, -.018), .020), ((side * .035, -.095, -.014), .013)):
            tip = knot + Vector(end)
            middle = knot.lerp(tip, .55) + Vector((0, .012 if end[1] > 0 else 0, -.012))
            up = (tip - knot).cross(AHEAD).normalized()
            sheet(kit, [[p - up * w, p + up * w] for p, w in ((knot, .005), (middle, wide), (tip, wide * .8))], ("canvas", .2, .5, .3, .7), -AHEAD, ("canvas", .2, .5, .3, .7))
        line = [body.around(side * a, y, AWAY + .006) for a, y in ((.46, 1.02), (.55, 1.07), (.68, 1.11))]
        sheet(kit, [[p - Vector((.014, 0, 0)), p + Vector((.014, 0, 0))] for p in line], ("canvas", .2, .5, .2, .6), AHEAD, ("canvas", .2, .5, .2, .6))


def gloves(kit, body, weights):
    """His hands of the second level of detail, 5 mm bigger, and a cuff."""
    mesh = bpy.data.objects["Adventurer_LOD1"]
    for side, name in ((1, "Part_Hand_R"), (-1, "Part_Hand_L")):
        group = mesh.vertex_groups[name].index
        own = [v.index for v in mesh.data.vertices if any(g.group == group and g.weight > .5 for g in v.groups)]
        made = {}
        for index in own:
            v = mesh.data.vertices[index]
            p, n = unity(v.co), unity(v.normal)
            weights[len(kit.part.points)] = body.weights(index, mesh)
            made[index] = (kit.vertex(p + n * .0055, n), p)
        for f in mesh.data.polygons:
            if all(i in made for i in f.vertices):
                # The paint from the side of the hand. Below the cuff the leather has no stitches.
                kit.face([made[i][0] for i in f.vertices], [sheets.patch_uv("bananaSkin", clamp(.5 + (made[i][1].z - .02) * 4.5), clamp(.20 + (made[i][1].y - .59) * 3.6)) for i in f.vertices], THINGS)
        bone = "Right" if side > 0 else "Left"
        elbow, hand = Vector((side * .268, .895, -.012)), Vector((side * .372, .745, .010))
        way = (elbow - hand).normalized()
        start = len(kit.part.points)
        kit.lathe([(.027, -.022), (.036, .004), (.055, .066), (.049, .069)], hand - way * .050, way, 10, ("canvas", 0, 1, .15, .9))
        for k in range(start, len(kit.part.points)):
            weights[k] = {bone + "Hand": .5, bone + "ForeArm": .5}


def rig(obj, weights, skeleton):
    groups = {}
    for index, own in enumerate(weights):
        total = sum(own.values())
        for name, weight in own.items():
            if name not in groups:
                groups[name] = obj.vertex_groups.new(name=name)
            groups[name].add([index], weight / total, "REPLACE")
    obj.parent = skeleton
    obj.modifiers.new("Armature", "ARMATURE").object = skeleton


def make(name, body):
    kit, weights = Kit(), {}
    if name == "Hat":
        outfits.wear(kit, outfits.felt_hat)
    else:
        outfits.wear(kit, outfits.straw_hat, 1.13)
    for k in range(len(kit.part.points)):
        weights[k] = {"Head": 1.0}
    if name == "Gardener":
        start = len(kit.part.points)
        apron(kit, body)
        for k in range(start, len(kit.part.points)):
            weights[k] = spine(unity(kit.part.points[k]))
        gloves(kit, body, weights)
    obj = kit.finish(name, looks.material, None, .15, .55, False)
    obj["made"] = "ArtSource/Outfits/build_outfits.py"
    if len(obj.data.vertices) != len(weights):
        raise SystemExit("Some points have no bone")
    return obj, [weights[k] for k in range(len(weights))]


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    folder = arguments[arguments.index("--render") + 1] if "--render" in arguments else None
    source = bpy.data.filepath
    for name in [one for one in ("Hat", "Gardener") if one in arguments] or ("Hat", "Gardener"):
        path = os.path.join(FOLDER, name + ".blend")
        if folder is None and os.path.exists(path) and "--force" not in arguments:
            print("KEPT", path)
            continue
        bpy.ops.wm.open_mainfile(filepath=source)
        body = Body()
        obj, weights = make(name, body)
        skeleton = bpy.data.objects["HumanSkeleton"]
        rig(obj, weights, skeleton)
        print("MADE", name, looks.triangles(obj), "triangles", "bones", len(obj.vertex_groups))
        if folder:
            for one in bpy.data.objects:
                one.hide_render = one.type == "MESH" and one.name not in (name, "Adventurer_LOD0")
                if one.type in ("LIGHT", "CAMERA"):
                    one.hide_render = True
            looks.light(bpy.context.scene, 2.6)
            looks.camera(bpy.context.scene, 640, 860)
            for number, turn in enumerate((20, 205)):
                a = math.radians(turn)
                looks.shoot(os.path.join(folder, f"{name}-{number}.png"), (math.sin(a) * 4.2, -math.cos(a) * 4.2, 1.35), (0, 0, 1.08 if name == "Gardener" else 1.4), 105 if name == "Gardener" else 150)
            continue
        for one in list(bpy.data.objects):
            if one not in (obj, skeleton):
                bpy.data.objects.remove(one)
        looks.save(path)


main()
