"""Makes the models of the forest in the style of reference.png: four trees, two bushes, rocks, a stump, grass, fallen
leaves, flat stones and Bigfoot's boat. It also gives the delivered fence and mushrooms the shared colors and rounder outlines.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Forest/forest_models.py -- [NAME ...] [--force] [--to FOLDER]

The .blend files are meant to be edited by hand later, so it never replaces one it already made unless --force says so. The
meshes that Santiago delivered are in git, in commit 8742df7.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import boat  # noqa: E402
from shapes import (Ball, Part, Trunk, add_balls, add_blade, add_branch, add_leaf, add_leaf_groups, leaf_spots,  # noqa: E402
                    nearest_on, smooth)

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
FOLDER = os.path.join(ROOT, "Assets", "Meshes", "Environment", "AutumnForest-new-meshes")
with open(os.path.join(HERE, "palette.json"), encoding="utf-8") as file:
    PALETTE = json.load(file)

# Color, roughness and texture of each material. Unity uses the same names, see ForestMaterials.cs.
MATERIALS = {
    "Autumn_LeavesGold": ("gold", 0.8, "LeafShade"), "Autumn_LeavesOrange": ("orange", 0.8, "LeafShade"),
    "Autumn_LeavesRed": ("red", 0.8, "LeafShade"), "Autumn_Rock": ("rock", 0.8, "LeafShade"),
    "Autumn_Stone": ("stone", 0.85, "LeafShade"), "Autumn_Bark": (None, 0.85, "Bark"), "Autumn_Wood": (None, 0.8, "Wood"),
    "Autumn_StumpRings": (None, 0.8, "StumpRings"), "Autumn_Grass": ("grass", 0.85, None),
    "Autumn_Cream": ("cream", 0.6, None), "Autumn_Cap": ("cap", 0.5, None), "Autumn_Boat": (None, 0.85, "Boat"),
    "Autumn_Yogurt": ("yogurt", 0.35, None),
}


# ---------------------------------------------------------------- materials

def linear(name):
    channels = [int(PALETTE[name][i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return (*[c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels], 1)


def picture(tree, name, is_color=True):
    path = os.path.join(FOLDER, "Textures", "Autumn_" + name + ".png")
    node = tree.nodes.new("ShaderNodeTexImage")
    node.image = bpy.data.images.load(path, check_existing=True)
    if not is_color:
        node.image.colorspace_settings.is_data = True
    return node


def material(name):
    """Makes it from the palette, or makes it again if the file brought its own."""
    color, roughness, texture = MATERIALS[name]
    made = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    made.use_nodes = True
    tree = made.node_tree
    shader = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    for node in [n for n in tree.nodes if n.type not in ("BSDF_PRINCIPLED", "OUTPUT_MATERIAL")]:
        tree.nodes.remove(node)
    shader.inputs["Roughness"].default_value = roughness
    base = shader.inputs["Base Color"]
    if color:
        base.default_value = made.diffuse_color = linear(color)
    if texture == "LeafShade":
        # One flat color. The texture only makes it darker where little light gets in.
        shade, mix = picture(tree, texture), tree.nodes.new("ShaderNodeMix")
        mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
        colors = [i for i in mix.inputs if i.type == "RGBA"]
        next(i for i in mix.inputs if i.type == "VALUE").default_value = 1
        colors[1].default_value = linear(color)
        tree.links.new(shade.outputs["Color"], colors[0])
        tree.links.new(next(o for o in mix.outputs if o.type == "RGBA"), base)
    elif texture:
        tree.links.new(picture(tree, texture).outputs["Color"], base)
        turn = tree.nodes.new("ShaderNodeNormalMap")
        tree.links.new(picture(tree, texture + "_Normal", False).outputs["Color"], turn.inputs["Color"])
        tree.links.new(turn.outputs["Normal"], shader.inputs["Normal"])
    return made


# ---------------------------------------------------------------- trees

# Height and thickness of the trunk, its roots and branches, and the balls of the crown.
TREES = {
    # Wide and heavy, like the one in front in the reference.
    "TreeOrangeA": dict(
        trunk=Trunk(5.4, 0.42, [(20, 1.1, 18), (88, .85, -16), (150, 1.15, 14), (222, .9, -20), (292, 1.2, 12)], (0.1, 0), seed=1),
        branches=[([(0.1, 0, 2.6), (.75, .05, 3.0), (1.3, 0, 3.4), (1.75, 0, 4.6)], .19, .11),
                  ([(-.1, 0, 2.9), (-.8, -.05, 3.2), (-1.35, .1, 3.7), (-1.7, .1, 4.8)], .18, .10),
                  ([(1.10, .02, 3.32), (1.45, -.3, 3.45), (1.6, -.8, 3.7), (1.6, -1.1, 4.5)], .10, .07, 0),
                  ([(0, .1, 3.1), (.1, .7, 3.4), (.15, 1.1, 3.9), (.2, 1.3, 4.8)], .15, .09)],
        balls=[((.1, .1, 6.65), (1.75, 1.7, 1.5)), ((1.85, -.15, 5.25), 1.55), ((-1.75, .15, 5.35), (1.5, 1.45, 1.4)),
               ((.25, 1.5, 5.2), (1.4, 1.35, 1.25)), ((.0, -1.4, 5.3), (1.45, 1.35, 1.3)), ((1.35, .9, 6.35), 1.1)]),
    # Leans and grows to one side.
    "TreeRedB": dict(
        trunk=Trunk(4.9, 0.36, [(5, .85, 16), (75, .95, -14), (160, 1.2, 18), (222, .9, -12), (300, .8, 16)], (1.05, .15), seed=2.6),
        branches=[([(.2, 0, 2.2), (-.4, 0, 2.6), (-.95, .05, 2.9), (-1.35, .05, 3.8)], .16, .09),
                  ([(.45, 0, 2.9), (1.1, -.1, 3.1), (1.8, -.2, 3.4), (2.2, -.25, 4.3)], .15, .09),
                  ([(.4, .05, 3.0), (.5, .7, 3.3), (.7, 1.1, 3.6), (.8, 1.25, 4.4)], .13, .08)],
        balls=[((1.05, .1, 5.9), (1.55, 1.5, 1.35)), ((2.35, -.25, 4.75), (1.25, 1.25, 1.1)), ((-.35, -.15, 5.1), (1.25, 1.2, 1.15)),
               ((-1.4, .05, 4.15), (.85, .85, .78)), ((.9, 1.3, 4.85), (1.15, 1.1, 1.0)), ((.95, -1.2, 4.8), (1.15, 1.1, 1.05))]),
    # Tall and slim, with its balls one above the other.
    "TreeGoldC": dict(
        trunk=Trunk(6.9, 0.34, [(40, .7, -12), (112, .8, 14), (185, .65, 10), (255, .85, -14), (330, .7, 12)], (-.2, .1), seed=4.1),
        branches=[([(0, 0, 3.7), (.55, 0, 4.0), (.95, .1, 4.4), (1.1, .15, 5.4)], .14, .08),
                  ([(-.05, 0, 4.1), (-.6, -.1, 4.3), (-1.0, -.15, 4.7), (-1.1, -.2, 5.7)], .13, .08),
                  ([(0, 0, 4.0), (0, -.6, 4.3), (.05, -.85, 4.8), (.05, -.9, 5.6)], .11, .07)],
        balls=[((-.2, .1, 8.7), (1.15, 1.1, 1.1)), ((.55, .3, 7.5), (1.2, 1.15, 1.05)), ((-.85, -.1, 7.3), (1.1, 1.1, 1.0)),
               ((1.1, .1, 6.1), (1.1, 1.05, .95)), ((-1.05, -.2, 6.1), (1.1, 1.05, .95)), ((0, -1.0, 6.3), (1.05, 1.0, .95)),
               ((.05, 1.05, 6.25), (1.0, .95, .9))]),
    # Young, and split in two close to the ground.
    "TreeOrangeD": dict(
        trunk=Trunk(1.5, 0.33, [(30, .7, 14), (120, .8, -12), (200, .65, 12), (285, .8, -14)], (0, 0), top=0.80, seed=5.7, root_height=.7),
        branches=[([(.04, 0, .9), (.12, .02, 1.8), (.85, .05, 2.2), (1.05, .1, 3.8)], .235, .13, 0),
                  ([(-.04, 0, .9), (-.10, 0, 1.7), (-.9, -.05, 2.0), (-1.05, -.05, 3.5)], .225, .13, 0),
                  ([(.72, .06, 2.38), (.9, -.35, 2.6), (.8, -.75, 2.9), (.6, -.85, 3.5)], .09, .06, 0)],
        balls=[((1.1, .1, 4.35), (1.2, 1.15, 1.05)), ((-1.05, -.05, 4.0), (1.1, 1.1, 1.0)), ((.05, .1, 5.05), (1.05, 1.0, .9)),
               ((.05, .85, 4.0), (.85, .85, .8)), ((.25, -.85, 3.95), (.9, .9, .8))]),
}


def shade_of(balls, low, high):
    """How much light gets to a point of the crown: less at the bottom and where two balls meet."""
    def shade(point, normal, number):
        light = 0.40 + 0.30 * (point.z - low) / (high - low) + 0.20 * normal.z
        for index, ball in enumerate(balls):
            if index != number:
                light -= 0.42 * (1 - smooth(0.98, 1.30, ball.share(point)))
        return light
    return shade


def tree(name, color):
    spec, seed = TREES[name], sum(map(ord, name)) % 13
    balls = [Ball(center, size, 46, seed + i * 3) for i, (center, size) in enumerate(spec["balls"])]
    low = min(b.center.z - b.size.z for b in balls)
    high = max(b.center.z + b.size.z for b in balls)
    shade = shade_of(balls, low, high)
    middle = sum((b.center for b in balls), Vector()) / len(balls)
    # Two groups of three leaves on each big ball.
    big = sorted(balls, key=lambda b: -max(b.size))[:5]
    spots = leaf_spots(big, seed, 2, middle)
    trunk = spec["trunk"]
    root = trunk.root_height
    fine = [-.3, -.08, .03, .09, .17, .27, .4, .55, .72, root + .1, 1.3, 1.8, 2.4, 3.1, 3.9, 4.8, 5.8]
    levels = [z for z in fine if z < trunk.height - .3] + [trunk.height]

    def level(sides, heights, limbs, rows, plates, edge, leaf_rows):
        part = Part()
        trunk.add(part, sides, heights, "Autumn_Bark", close=True)
        skin = nearest_on(part, 0)
        for points, start, end, *flare in spec["branches"]:
            points = [Vector(p) for p in points]
            if not flare:
                # From the middle of the trunk, wherever it bends to.
                points[0] = trunk.middle(points[0].z)
            add_branch(part, points, start, end, "Autumn_Bark", limbs, rows, skin, *flare)
        first = len(part.faces)
        add_balls(part, balls, color, shade, plates, edge)
        if leaf_rows:
            add_leaf_groups(part, spots, nearest_on(part, first), 0.58, color, leaf_rows)
        return part

    return [level(46, levels, 10, 7, 1.0, 0.06, 5), level(22, levels[1::2] + levels[-1:], 6, 4, 0.85, 0, 2),
            level(10, [-.1, .15, root, trunk.height * .8, trunk.height], 4, 2, 0.42, 0, 0)]


# ---------------------------------------------------------------- the rest

def bush(balls, color, seed):
    def build():
        shapes = [Ball(center, size, 40, seed + i * 3) for i, (center, size) in enumerate(balls)]
        shade = shade_of(shapes, -0.1, max(b.center.z + b.size.z for b in shapes))
        middle = sum((b.center for b in shapes), Vector()) / len(shapes)
        spots = leaf_spots(sorted(shapes, key=lambda b: -max(b.size))[:2], seed, 2, middle, 0.12, 0.72)

        def level(plates, edge, rows):
            part = Part()
            add_balls(part, shapes, color, shade, plates, edge)
            if rows:
                add_leaf_groups(part, spots, nearest_on(part, 0), 0.36, color, rows)
            return part
        return [level(1.0, 0.04, 5), level(0.8, 0, 2), level(0.42, 0, 0)]
    return build


def rock(size, plates, seed, uneven):
    def build():
        ball = Ball((0, 0, size[2] * 0.42), size, plates, seed, uneven)

        def shade(point, normal, number):
            return 0.55 + 0.3 * normal.z + 0.12 * point.z / size[2]

        def level(share, edge):
            part = Part()
            add_balls(part, [ball], "Autumn_Rock", shade, share, edge, soft=0.12)
            return part
        return [level(1, 0.035 * size[0]), level(1, 0)]
    return build


def path_stone():
    """Lies half buried in the path."""
    part = Part()
    ball = Ball((0, 0, 0), (0.5, 0.36, 0.16), 15, 3, 0.10)
    add_balls(part, [ball], "Autumn_Stone", lambda point, normal, number: 0.6 + 0.35 * normal.z, 1, 0.03, soft=0.1)
    return [part]


def stump():
    trunk = Trunk(0.62, 0.44, [(15, .5, 14), (95, .6, -12), (170, .5, 12), (240, .62, -14), (310, .5, 10)], top=1.0, seed=7.3, root_height=.5)
    part = Part()
    levels = [-.25, -.06, .03, .09, .17, .27, .4, .52, .6, .62]
    trunk.add(part, 40, levels, "Autumn_Bark")
    ring = [trunk.point(2 * math.pi * i / 40, 0.62) for i in range(40)]
    middle = sum(ring, Vector()) / 40
    # The cut is a little lower than the bark around it.
    inner = [middle + (p - middle) * 0.97 - Vector((0, 0, 0.015)) for p in ring]
    corners = [part.vertex(p, (0, 0, 1)) for p in inner]
    uvs = [(0.5 + 0.485 * math.cos(2 * math.pi * i / 40), 0.5 + 0.485 * math.sin(2 * math.pi * i / 40)) for i in range(40)]
    part.face(corners, uvs, "Autumn_StumpRings")
    rim = [part.vertex(p, (0, 0, 1)) for p in ring]
    for i in range(40):
        j = (i + 1) % 40
        part.face([rim[i], rim[j], corners[j], corners[i]], [(i / 40, .1), (j / 40, .1), (j / 40, .11), (i / 40, .11)], "Autumn_Bark")
    return [part]


def lay_down(part, sink):
    """Turns what stands up into something that lies along X on the ground, half sunk into it."""
    for i, (point, normal) in enumerate(zip(part.points, part.normals)):
        part.points[i], part.normals[i] = Vector((point.z, point.y, -point.x)), Vector((normal.z, normal.y, -normal.x))
    # The roots may reach lower than the trunk, and those go into the ground.
    lowest = min(p.z for p in part.points if p.x > 1.5)
    length = max(p.x for p in part.points)
    for point in part.points:
        point.z -= lowest + sink
        point.x -= length / 2
    return part


def fallen(height, radius, roots, bend, seed, stubs, sink):
    """A tree on the ground: its trunk, a few broken branches, and the rings where it was cut or where it broke."""
    def build():
        trunk = Trunk(height, radius, roots, bend, top=0.82, seed=seed, root_height=0.7)

        def end(part, ring, out, size, cut):
            """Closes the open end of a trunk or a branch."""
            count = len(ring)
            corners = [part.vertex(p, out) for p in ring]
            uvs = [(0.5 + size * math.cos(2 * math.pi * i / count), 0.5 + size * math.sin(2 * math.pi * i / count)) for i in range(count)]
            part.face(corners, uvs, cut)

        def level(sides, heights, limb):
            part = Part()
            trunk.add(part, sides, heights, "Autumn_Bark")
            # The bark repeats after a while, and a trunk this long would show where.
            most = max(v for face in part.uvs for _, v in face)
            part.uvs = [[(u, v * min(0.97 / most, 1)) for u, v in face] for face in part.uvs]
            skin = nearest_on(part, 0)
            for z, way, long, thick in stubs if limb else ():
                way = math.radians(way)
                out = Vector((math.cos(way), math.sin(way), 0.35)).normalized()
                start = trunk.middle(z)
                points = [start + out * (radius * (t > 0) + long * t) + Vector((0, 0, .1 * t * t)) for t in (0, .3, .7, 1)]
                add_branch(part, points, thick, thick * 0.7, "Autumn_Bark", limb, 3, skin)
                end(part, part.points[-limb - 1:-1], out, 0.2, "Autumn_StumpRings")
            around = trunk.angles(sides)[:-1]
            # Under the roots there was only earth.
            end(part, [trunk.point(a, heights[0]) for a in around], (0, 0, -1), *((0.02, "Autumn_Bark") if roots else (0.485, "Autumn_StumpRings")))
            end(part, [trunk.point(a, heights[-1]) for a in around], (0, 0, 1), 0.485, "Autumn_StumpRings")
            return lay_down(part, sink)

        low = [0, .06, .14, .24, .38, .55, .75] if roots else [0, .55]
        fine = [z for z in low + [1.1, 1.6, 2.2, 2.9, 3.6, 4.3, 5.0, 5.7] if z < height - 0.2] + [height]
        return [level(30, fine, 8), level(12, fine[:-1:3] + [height], 0)]
    return build


def grass_tuft():
    part = Part()
    for i, (way, length, width, lean) in enumerate(((80, .42, .058, .22), (195, .31, .052, .60), (330, .33, .054, .55),
                                                    (255, .22, .044, .80))):
        way = math.radians(way)
        add_blade(part, (0.045 * math.cos(way), 0.045 * math.sin(way), 0), way, length, width, lean, "Autumn_Grass", 5 if i < 3 else 4)
    return [part]


def fallen_leaves():
    part = Part()
    flat = (lambda point, reach=0: (Vector((point.x, point.y, 0.012)), Vector((0, 0, 1))))
    for x, y, turn, size in ((-.17, .05, 20, 1.0), (.13, .16, 150, .85), (.10, -.16, 265, .92)):
        way = Vector((math.cos(math.radians(turn)), math.sin(math.radians(turn)), 0))
        side = Vector((-way.y, way.x, 0))
        add_leaf(part, flat, Vector((x, y, 0)) - way * 0.1, way, side, 0.24 * size, 0.068 * size, "Autumn_LeavesOrange", 0.85, 3)
    return [part]


def delivered(name, rounder):
    """One of the meshes that Santiago made, with a rounder outline if it needs one."""
    path = os.path.join(FOLDER, name + ".blend")
    bpy.ops.wm.open_mainfile(filepath=path)
    obj = next(o for o in bpy.data.objects if o.type == "MESH")
    if "made" not in obj:
        obj.name = obj.data.name = name
        if rounder:
            modifier = obj.modifiers.new("Rounder", "SUBSURF")
            modifier.levels = 1
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.modifier_apply(modifier=modifier.name)
    for one in obj.data.materials:
        material(one.name)
    return [obj]


MODELS = {
    "TreeOrangeA": lambda: tree("TreeOrangeA", "Autumn_LeavesOrange"),
    "TreeRedB": lambda: tree("TreeRedB", "Autumn_LeavesRed"),
    "TreeGoldC": lambda: tree("TreeGoldC", "Autumn_LeavesGold"),
    "TreeOrangeD": lambda: tree("TreeOrangeD", "Autumn_LeavesOrange"),
    "BushGold": bush([((0, 0, .55), (.95, .85, .82)), ((.85, .15, .38), (.62, .6, .55)), ((-.75, -.2, .4), (.68, .62, .58))], "Autumn_LeavesGold", 3),
    "BushRed": bush([((.1, 0, .5), (.82, .8, .75)), ((-.65, .1, .52), (.72, .68, .72)), ((.7, -.25, .3), (.5, .5, .45)),
                     ((-.1, .6, .35), (.6, .5, .5))], "Autumn_LeavesRed", 8),
    "RockA": rock((1.0, 0.85, 0.72), 26, 2, 0.08),
    "RockB": rock((0.8, 0.72, 0.95), 22, 6, 0.10),
    # One torn out with its roots, and one that was sawn.
    "LogRoots": fallen(6.2, 0.44, [(20, .75, 14), (100, .9, -12), (175, .7, 12), (250, .95, -14), (320, .7, 10)], (.35, .2), 3.4,
                       [(2.6, 60, .55, .11), (3.9, 170, .7, .12), (4.9, 300, .45, .09)], 0.10),
    "LogCut": fallen(4.4, 0.50, [], (.12, .1), 8.2, [(1.5, 110, .4, .12), (3.1, 215, .5, .10)], 0.09),
    "PathStone": path_stone, "Stump": stump, "GrassTuft": grass_tuft, "FallenLeaves": fallen_leaves,
    # Run paint_boat.py too after changing its shape: its texture follows it.
    "Boat": lambda: [boat.make()[0]],
    "Fence": lambda: delivered("Fence", True), "Mushrooms": lambda: delivered("Mushrooms", False),
}


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    force = "--force" in arguments
    target = FOLDER
    if "--to" in arguments:
        at = arguments.index("--to")
        target = arguments[at + 1]
        del arguments[at:at + 2]
    for name in [a for a in arguments if a != "--force"] or MODELS:
        path = os.path.join(target, name + ".blend")
        if os.path.exists(path) and not force:
            bpy.ops.wm.open_mainfile(filepath=path)
            if any("made" in o for o in bpy.data.objects):
                print("KEPT", path)
                continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        levels = MODELS[name]()
        count = []
        for number, level in enumerate(levels):
            obj = level
            if isinstance(level, Part):
                obj = level.build(name if len(levels) == 1 else f"{name}_LOD{number}", material)
            obj["made"] = "ArtSource/Forest/forest_models.py"
            # Only the best level shows when the file opens.
            obj.hide_set(number > 0)
            count.append(sum(len(p.vertices) - 2 for p in obj.data.polygons))
        bpy.ops.outliner.orphans_purge(do_recursive=True)
        # Git keeps the old versions.
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
        if target == FOLDER:
            bpy.ops.file.make_paths_relative()
            bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
        print("MADE", name, count)


main()
