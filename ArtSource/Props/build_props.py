"""Creates the gray-box models as .blend files, which Unity imports directly.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Props/build_props.py -- [NAME ...] [--force]

Without names it makes every model that doesn't exist yet. The .blend files are meant to be edited by hand later, so it
never replaces one unless --force says so.
The lake follows the ground in Ground.blend, so make it again if that changes.
After it, run Tools > Big Foot > Rebuild Game Scene in Unity if the ground or a size changed.
"""
import json
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from blendkit import Model, to_blender  # noqa: E402
from mathutils import Vector, noise  # noqa: E402
from mathutils.geometry import delaunay_2d_cdt  # noqa: E402
from mathutils.kdtree import KDTree  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ENVIRONMENT = os.path.join(ROOT, "Assets", "Meshes", "Environment")
CHARACTERS = os.path.join(ROOT, "Assets", "Meshes", "Characters")
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "layout.json"), encoding="utf-8") as file:
    LAYOUT = json.load(file)

# Unity shares one material for each name, so the same name must have the same color everywhere.
SOIL = ("Ground", (0.42, 0.54, 0.23))  # Unity paints grass and dirt on it with ForestGround.shader.
WATER = ("Water", (0.20, 0.55, 0.72), 0.15)
LOGS = ("Logs", (0.45, 0.28, 0.16))
ROOF = ("Roof", (0.33, 0.22, 0.16))
METAL = ("Metal", (0.62, 0.66, 0.68))
COUCH = ("Couch", (0.18, 0.50, 0.47))
DARK = ("Dark", (0.13, 0.12, 0.12))
ORANGE = ("Orange", (0.91, 0.52, 0.24))
SKIN = ("Skin", (0.87, 0.66, 0.50))
CLOTH = ("Cloth", (0.80, 0.80, 0.80))  # Unity paints it with the player's color.
PANTS = ("Pants", (0.25, 0.27, 0.36))


# ---------------------------------------------------------------- ground

def vector(point):
    return Vector((point["x"], point["y"]))


def share(start, end, value):
    return min(max((value - start) / (end - start), 0.0), 1.0)


def smooth(t):
    return t * t * (3 - 2 * t)


def lake_share(at):
    """0 in the middle of the lake and 1 on its shore."""
    offset = at - vector(LAYOUT["lake"])
    half = vector(LAYOUT["lakeHalf"])
    return math.hypot(offset.x / half.x, offset.y / half.y)


def path_distance(at):
    points = [vector(p) for p in LAYOUT["path"]]
    nearest = math.inf
    for start, end in zip(points, points[1:]):
        step = end - start
        along = min(max((at - start).dot(step) / step.length_squared, 0), 1)
        nearest = min(nearest, (at - start - step * along).length)
    return nearest


def pit_drop(at):
    depth, radius, ramp_length = LAYOUT["pitDepth"], LAYOUT["pitRadius"], LAYOUT["rampLength"]
    drop = 0.0
    for pit in LAYOUT["pits"]:
        offset, ramp = at - vector(pit["center"]), vector(pit["ramp"])
        drop = max(drop, depth * share(radius + 0.7, radius, offset.length))
        along, across = offset.dot(ramp), abs(offset.x * ramp.y - offset.y * ramp.x)
        if along > 0:
            drop = max(drop, depth * share(radius + ramp_length, radius - 0.5, along) * share(2.3, 1.6, across))
    return drop


def pit_distance(at, pit):
    """Meters to the edge of a pit or its ramp, negative inside."""
    offset, ramp = at - vector(pit["center"]), vector(pit["ramp"])
    along, across = offset.dot(ramp), abs(offset.x * ramp.y - offset.y * ramp.x)
    end = LAYOUT["pitRadius"] + LAYOUT["rampLength"]
    out = Vector((max(-along, along - end, 0), max(across - 2.2, 0)))
    return min(offset.length - LAYOUT["pitRadius"] - 0.7, out.length or max(-along, along - end, across - 2.2))


def wander(x, z, size, seed):
    return noise.noise(Vector((x / size, z / size, seed)))


def dirt_distance(x, z):
    """Meters to the edge between grass and dirt, negative on the dirt. Nothing in a forest has a straight edge."""
    at = Vector((x, z))
    wide, small = wander(x, z, 4.6, 1.5), wander(x, z, 1.5, 7.5)
    path = path_distance(at) - 1.55 - 0.85 * wide - 0.28 * small
    road = abs(z - LAYOUT["roadY"]) - 2.6 - 0.5 * wide - 0.20 * small
    shore = (lake_share(at) - 1.07) * vector(LAYOUT["lakeHalf"]).y - 0.9 * wide - 0.2 * small
    offset, half = at - vector(LAYOUT["cabin"]), vector(LAYOUT["cabinHalf"])
    cabin = Vector((max(abs(offset.x) - half.x, 0), max(abs(offset.y) - half.y, 0))).length - 1.0 - 0.4 * wide - 0.2 * small
    offset = at - vector(LAYOUT["van"])
    van = (math.hypot(offset.x / 4.4, offset.y / 2.3) - 1) * 2.3 - 0.2 * small
    pits = min(pit_distance(at, pit) for pit in LAYOUT["pits"]) - 0.25 * wide - 0.15 * small
    return min(path, road, shore, cabin, van, pits)


def ground_height(x, z, distance=None):
    at = Vector((x, z))
    distance = dirt_distance(x, z) if distance is None else distance
    # Mounds of every size, flat around every place so nothing floats or sinks.
    flat = min(share(8, 17, (at - vector(LAYOUT[place])).length) for place in ("cabin", "van"))
    flat = smooth(min(flat, share(1.1, 1.7, lake_share(at)), *(share(5, 13, (at - vector(p["center"])).length) for p in LAYOUT["pits"])))
    on_grass = smooth(share(0.2, 5.0, distance))
    bumps = 2.3 * wander(x, z, 21, 7.0) + on_grass * (0.95 * wander(x, z, 8.5, 3.0) + 0.45)
    # Small lumps even where it is flat. They keep it soft and uneven under the feet.
    lumps = on_grass * 0.26 * wander(x, z, 3.1, 5.0) + 0.05 * wander(x, z, 1.1, 9.0)
    # The grass ends in a thick round lip over the dirt, and the dirt is worn down in the middle.
    lip = 0.22 * smooth(share(-0.05, 0.20, distance)) + 0.06 * math.exp(-((distance - 0.32) / 0.20) ** 2)
    worn = -0.10 * smooth(share(0.0, -1.4, distance))
    lake_floor = 1.2 * smooth(share(1.0, 0.7, lake_share(at)))
    return bumps * flat + lumps * (0.35 + 0.65 * flat) + lip + worn - pit_drop(at) - lake_floor


def ground_points(half):
    """Few points on the open grass, and rows of them along the edge of the dirt, where the shape needs them."""
    taken = {}

    def add(x, z, gap):
        cell = (math.floor(x / 0.25), math.floor(z / 0.25))
        for i in range(-2, 3):
            for j in range(-2, 3):
                for a, b, other in taken.get((cell[0] + i, cell[1] + j), ()):
                    if (a - x) ** 2 + (b - z) ** 2 < min(gap, other) ** 2:
                        return
        taken.setdefault(cell, []).append((x, z, gap))

    # The border of the map first, evenly.
    for i in range(121):
        t = 2 * i / 120 - 1
        for x, z in ((t * half.x, -half.y), (t * half.x, half.y), (-half.x, t * half.y), (half.x, t * half.y)):
            add(x, z, 0.4)
    rows = (0.03, 0.20, -0.08, 0.36, 0.60, -0.35)
    near = []
    step = 0.55
    for i in range(int(2 * half.x / step)):
        for j in range(int(2 * half.y / step)):
            x, z = -half.x + (i + 0.5) * step, -half.y + (j + 0.5) * step
            if abs(dirt_distance(x, z)) < 0.95:
                near.append((x, z))
    for row in rows:
        for x, z in near:
            for a in (-0.14, 0.14):
                for b in (-0.14, 0.14):
                    p, q = x + a, z + b
                    # Slide it to the row it belongs to.
                    for _ in range(3):
                        d = dirt_distance(p, q)
                        slope = Vector((dirt_distance(p + 0.05, q) - d, dirt_distance(p, q + 0.05) - d)) / 0.05
                        if slope.length < 0.2:
                            break
                        move = slope * ((row - d) / slope.length_squared)
                        p, q = p + move.x, q + move.y
                    if abs(dirt_distance(p, q) - row) < 0.03 and abs(p) < half.x - 0.1 and abs(q) < half.y - 0.1:
                        add(p, q, 0.24 if abs(row) < 0.3 else 0.32)
    for size in (0.55, 1.15):
        for i in range(int(2 * half.x / size)):
            for j in range(int(2 * half.y / size)):
                x = -half.x + (i + 0.5 + 0.35 * wander(i * 1.7, j * 1.3, 1, 2.0)) * size
                z = -half.y + (j + 0.5 + 0.35 * wander(i * 1.3, j * 1.7, 1, 8.0)) * size
                steep = any(2.2 < (Vector((x, z)) - vector(p["center"])).length < 4.4 or 0 < -pit_distance(Vector((x, z)), p) < 1.2
                            for p in LAYOUT["pits"])
                if size > 1 or steep:
                    add(x, z, 0.38 if steep else 0.62)
    return [(x, z) for cell in taken.values() for x, z, _ in cell]


def ground(model):
    half = vector(LAYOUT["half"]) + Vector((1, 1)) * LAYOUT["edgeWidth"]
    points = ground_points(half)
    _, _, triangles, *_ = delaunay_2d_cdt([Vector(p) for p in points], [], [], 0, 1e-5)
    layer = model.mesh.loops.layers.uv.new("Dirt")
    distances = [dirt_distance(x, z) for x, z in points]
    corners = [model.mesh.verts.new(to_blender((x, ground_height(x, z, d), z))) for (x, z), d in zip(points, distances)]
    number = model._material(SOIL)
    for triangle in triangles:
        face = model.mesh.faces.new([corners[i] for i in triangle])
        face.normal_update()
        if face.normal.z < 0:
            face.normal_flip()
        face.smooth = True
        face.material_index = number
    for vertex, distance in zip(corners, distances):
        # 0.5 on the edge between grass and dirt, more on the dirt. ForestGround.shader draws the edge there.
        for loop in vertex.link_loops:
            loop[layer].uv = (min(max(0.5 - distance / 4, 0), 1), 0)


def lake(model):
    """A flat sheet with the same triangles as the ground below, each cut in four so the waves can bend it.

    Its UV says how deep the water is and how far the shore is, in meters, both negative on dry land. ForestWater.shader
    needs them for the color and the foam.
    """
    with bpy.data.libraries.load(os.path.join(ENVIRONMENT, "Ground.blend")) as (_, wanted):
        wanted.meshes = ["Ground"]
    soil, level, center = wanted.meshes[0], LAYOUT["waterLevel"], vector(LAYOUT["lake"])
    # Back to Unity's x and z, and how deep the water is there.
    points = [(-v.co.x, -v.co.y, level - v.co.z) for v in soil.vertices]
    # The waves never climb this high over the sand.
    reach = 0.15
    under = [tuple(face.vertices) for face in soil.polygons
             if any(points[i][2] > -reach and lake_share(Vector(points[i][:2])) < 1.2 for i in face.vertices)]

    shore = []
    for face in under:
        for i in range(3):
            a, b = points[face[i]], points[face[(i + 1) % 3]]
            if (a[2] > 0) != (b[2] > 0):
                t = a[2] / (a[2] - b[2])
                shore.append(((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)))
    tree = KDTree(len(shore))
    for i, (x, z) in enumerate(shore):
        tree.insert((x, z, 0), i)
    tree.balance()

    corners, data = {}, {}

    def corner(*ends):
        key = tuple(sorted(set(ends)))
        if key not in corners:
            x, z, depth = (sum(points[i][k] for i in ends) / len(ends) for k in range(3))
            corners[key] = model.mesh.verts.new(to_blender((x - center.x, 0, z - center.y)))
            data[corners[key]] = (depth, math.copysign(tree.find((x, z, 0))[2], depth))
        return corners[key]

    number = model._material(WATER)
    layer = model.mesh.loops.layers.uv.new("Shore")
    for a, b, c in under:
        ab, bc, ca = corner(a, b), corner(b, c), corner(c, a)
        for ring in ((corner(a), ab, ca), (ab, corner(b), bc), (ca, bc, corner(c)), (ab, bc, ca)):
            face = model.mesh.faces.new(ring)
            face.normal_update()
            if face.normal.z < 0:
                face.normal_flip()
            face.smooth = True
            face.material_index = number
            for loop in face.loops:
                loop[layer].uv = data[loop.vert]
    bpy.data.meshes.remove(soil)


# ---------------------------------------------------------------- cabin

def cabin(model):
    x, z = LAYOUT["cabinHalf"]["x"], LAYOUT["cabinHalf"]["y"]
    door, door_top, sill, lintel, window = 1.4, 3.5, 1.2, 2.6, 1.0
    model.box((0, 0, 0), (x * 2, 0.12, z * 2), ROOF)

    def log(start, end):
        model.cone(start, end, 0.21, 0.21, LOGS, sides=6)

    # Stacked logs, 4 m tall. Bigfoot is 3 m tall and has to fit through the door.
    for row in range(10):
        y = 0.2 + row * 0.4
        log((-x - 0.4, y, z), (x + 0.4, y, z))
        if y < door_top:
            log((-x - 0.4, y, -z), (-door, y, -z))
            log((door, y, -z), (x + 0.4, y, -z))
        else:
            log((-x - 0.4, y, -z), (x + 0.4, y, -z))
        for side in (-x, x):
            if sill < y < lintel:
                log((side, y, -z - 0.4), (side, y, -window))
                log((side, y, window), (side, y, z + 0.4))
            else:
                log((side, y, -z - 0.4), (side, y, z + 0.4))
    for side in (-1, 1):
        model.box((side * 2.45, 5.1, 0), (5.7, 0.25, z * 2 + 1.4), ROOF, tilt=side * -26)
        # Fills the triangle under the roof.
        for step in range(5):
            model.box((0, 4.15 + step * 0.4, side * z), (x * 2 - 0.6 - step * 1.65, 0.4, 0.3), LOGS)


def couch(model):
    model.box((0, 0.4, 0.1), (3.0, 0.8, 1.3), COUCH)
    model.box((0, 1.0, -0.6), (3.0, 1.4, 0.35), COUCH)
    for side in (-1, 1):
        model.box((side * 1.6, 0.65, 0.05), (0.35, 1.3, 1.5), COUCH)


def tv(model):
    model.box((0, 0.3, 0), (1.3, 0.6, 0.6), LOGS)
    model.box((0, 1.1, 0), (1.4, 1.0, 0.75), ORANGE)
    model.box((-0.15, 1.1, 0.37), (0.95, 0.75, 0.05), DARK)
    for side in (-1, 1):
        model.cone((side * 0.08, 1.6, 0), (side * 0.45, 2.2, 0), 0.02, 0.02, METAL, sides=5)


def yogurt_machine(model):
    model.box((0, 0.45, 0), (1.6, 0.9, 1.0), METAL)
    model.cone((-0.3, 0.9, 0), (-0.3, 2.2, 0), 0.45, 0.45, METAL, sides=12)
    model.blob((-0.3, 2.2, 0), (0.45, 0.3, 0.45), ORANGE)
    model.cone((0.45, 0.9, 0), (0.45, 1.7, 0), 0.12, 0.12, METAL)
    model.cone((0.45, 1.65, 0), (0.45, 1.65, 0.45), 0.09, 0.09, METAL)


# ---------------------------------------------------------------- photographer

def photographer(model):
    """1.75 m tall. The whole body follows Body, which squashes when crouching, and the head turns on its own."""
    model.bone("Root", (0, 0, 0), (0, 0.1, 0))
    model.bone("Body", (0, 0, 0), (0, 1.3, 0), "Root")
    model.bone("Head", (0, 1.32, 0), (0, 1.75, 0), "Body")
    for side in (-1, 1):
        model.cone((side * 0.12, 0.05, 0), (side * 0.11, 0.75, 0), 0.085, 0.11, PANTS, bone="Body")
        model.blob((side * 0.12, 0.07, 0.05), (0.09, 0.07, 0.15), DARK, bone="Body")
        # Elbows bent, ready to hold the camera and the photos.
        model.cone((side * 0.25, 1.2, 0), (side * 0.33, 0.93, 0.05), 0.075, 0.065, CLOTH, bone="Body")
        model.cone((side * 0.33, 0.93, 0.05), (side * 0.26, 1.0, 0.32), 0.065, 0.055, CLOTH, bone="Body")
        model.blob((side * 0.255, 1.01, 0.37), (0.065, 0.06, 0.075), SKIN, bone="Body")
    model.blob((0, 1.0, 0), (0.26, 0.36, 0.19), CLOTH, detail=2, bone="Body")
    model.box((0, 1.05, -0.24), (0.32, 0.42, 0.18), ORANGE, bone="Body")
    model.cone((0, 1.28, 0), (0, 1.42, 0.01), 0.07, 0.07, SKIN, bone="Head")
    model.blob((0, 1.53, 0.01), (0.17, 0.19, 0.18), SKIN, detail=2, bone="Head")
    model.blob((0, 1.51, 0.2), (0.03, 0.035, 0.035), SKIN, detail=0, bone="Head")
    for side in (-1, 1):
        model.blob((side * 0.065, 1.56, 0.17), (0.02, 0.028, 0.015), DARK, bone="Head")
    model.cone((0, 1.6, 0), (0, 1.75, -0.01), 0.185, 0.12, CLOTH, sides=10, bone="Head")
    model.box((0, 1.62, 0.22), (0.24, 0.025, 0.17), CLOTH, bone="Head")


MODELS = {
    "Ground": (ENVIRONMENT, ground),
    "Lake": (ENVIRONMENT, lake),
    "Cabin": (ENVIRONMENT, cabin),
    "Couch": (ENVIRONMENT, couch),
    "TV": (ENVIRONMENT, tv),
    "YogurtMachine": (ENVIRONMENT, yogurt_machine),
    "Photographer": (os.path.join(CHARACTERS, "Photographer"), photographer),
}


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    force = "--force" in arguments
    names = [a for a in arguments if a != "--force"] or list(MODELS)
    for name in names:
        folder, build = MODELS[name]
        path = os.path.join(folder, name + ".blend")
        if os.path.exists(path) and not force:
            print("KEPT", path)
            continue
        model = Model(name)
        build(model)
        model.save(path)


main()
