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


def line_distance(name, at):
    """Meters to the middle of the path, the road or the river."""
    nearest = math.inf
    for (ax, ay), (sx, sy), squared in LINES[name]:
        along = min(max(((at.x - ax) * sx + (at.y - ay) * sy) / squared, 0), 1)
        nearest = min(nearest, (at.x - ax - sx * along) ** 2 + (at.y - ay - sy * along) ** 2)
    return math.sqrt(nearest)


def segments(points):
    for start, end in zip(points, points[1:]):
        step = (end["x"] - start["x"], end["y"] - start["y"])
        yield (start["x"], start["y"]), step, step[0] ** 2 + step[1] ** 2


LINES = {name: list(segments(LAYOUT[name])) for name in ("path", "road", "river")}


def past_the_cliff(x, z):
    """Meters west of the edge of the cliff, negative on the forest's side."""
    return LAYOUT["cliff"] - x + 5.0 * wander(z, 3.0, 26, 4.0) + 1.6 * wander(z, 9.0, 7, 6.0)


def past_the_foot(x, z):
    """Meters north of the foot of the mountain, negative on the forest's side."""
    return z - LAYOUT["mountain"] + 3.5 * wander(x, 5.0, 24, 2.0) + 1.2 * wander(x, 2.0, 6, 8.0)


def rock_height(x, z):
    """How much the cliff goes down and the mountain goes up. Both are too steep to climb."""
    drop = LAYOUT["cliffDepth"] * share(0.0, 9.0, past_the_cliff(x, z))
    past = past_the_foot(x, z)
    if past <= 0:
        return -drop
    # A wall first, then a slope up to a ridge with a high peak behind the cabin.
    peak = 58 + 30 * wander(x, 1.0, 62, 5.0) + 42 * math.exp(-((x + 14) / 46) ** 2) + 14 * wander(x, 4.0, 23, 3.0)
    rough = 9 * wander(x, z, 17, 1.0) + 4 * wander(x, z, 8, 6.0)
    return -drop + 15 * share(0, 7, past) + max(peak - 15 + rough, 12) * share(5, 72, past) ** 0.85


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
    road = line_distance("road", at) - 2.6 - 0.5 * wide - 0.20 * small
    river = line_distance("river", at) - LAYOUT["riverHalf"] - 1.0 - 0.9 * wide - 0.2 * small
    if not inside(x, z, 6):
        return min(road, river)
    path = line_distance("path", at) - 1.55 - 0.85 * wide - 0.28 * small
    shore = (lake_share(at) - 1.07) * vector(LAYOUT["lakeHalf"]).y - 0.9 * wide - 0.2 * small
    offset, half = at - vector(LAYOUT["cabin"]), vector(LAYOUT["cabinHalf"])
    cabin = Vector((max(abs(offset.x) - half.x, 0), max(abs(offset.y) - half.y, 0))).length - 1.0 - 0.4 * wide - 0.2 * small
    offset = at - vector(LAYOUT["van"])
    van = (math.hypot(offset.x / 5.2, offset.y / 3.4) - 1) * 3.4 - 0.2 * small
    pits = min(pit_distance(at, pit) for pit in LAYOUT["pits"]) - 0.25 * wide - 0.15 * small
    return min(path, road, river, shore, cabin, van, pits)


def inside(x, z, margin=0.0):
    half = LAYOUT["half"]
    return abs(x) < half["x"] + margin and abs(z) < half["y"] + margin


def ground_height(x, z, distance=None):
    at = Vector((x, z))
    distance = dirt_distance(x, z) if distance is None else distance
    # Mounds of every size, flat around every place so nothing floats or sinks.
    flat = min(share(8, 17, (at - vector(LAYOUT[place])).length) for place in ("cabin", "van"))
    river = line_distance("river", at)
    flat = min(flat, share(LAYOUT["riverHalf"] + 0.5, LAYOUT["riverHalf"] + 9, river))
    flat = smooth(min(flat, share(1.1, 1.7, lake_share(at)), *(share(5, 13, (at - vector(p["center"])).length) for p in LAYOUT["pits"])))
    on_grass = smooth(share(0.2, 5.0, distance))
    bumps = 2.3 * wander(x, z, 21, 7.0) + on_grass * (0.95 * wander(x, z, 8.5, 3.0) + 0.45)
    # Small lumps even where it is flat. They keep it soft and uneven under the feet.
    lumps = on_grass * 0.26 * wander(x, z, 3.1, 5.0) + 0.05 * wander(x, z, 1.1, 9.0)
    # The grass ends in a thick round lip over the dirt, and the dirt is worn down in the middle.
    lip = 0.22 * smooth(share(-0.05, 0.20, distance)) + 0.06 * math.exp(-((distance - 0.32) / 0.20) ** 2)
    worn = -0.10 * smooth(share(0.0, -1.4, distance))
    lake_floor = 1.2 * smooth(share(1.0, 0.7, lake_share(at)))
    river_floor = 1.5 * smooth(share(LAYOUT["riverHalf"], LAYOUT["riverHalf"] * 0.45, river)) * share(4, 0, past_the_foot(x, z))
    # At the top of the cliff the ground goes up a little, so nobody falls without seeing the edge first.
    edge = 0.7 * math.exp(-((past_the_cliff(x, z) + 1.5) / 1.8) ** 2)
    return (bumps * flat + lumps * (0.35 + 0.65 * flat) + lip + worn - pit_drop(at) - lake_floor - river_floor + edge
            + rock_height(x, z))


def world():
    """The corners of everything that can be seen from the area where players walk."""
    half, outer = LAYOUT["half"], LAYOUT["outer"]
    return -half["x"] - outer, half["x"] + outer, -half["y"] - outer, LAYOUT["mountain"] + 84


def ground_points():
    """Few points on the open grass, and rows of them along the edge of the dirt, where the shape needs them. Outside of the
    area where players walk there are only a few, because nobody sees that ground from up close."""
    taken = {}
    west, east, south, north = world()

    def add(x, z, gap):
        size = 0.7
        cell = (math.floor(x / size), math.floor(z / size))
        reach = 1 if gap <= size else math.ceil(gap / size)
        for i in range(-reach, reach + 1):
            for j in range(-reach, reach + 1):
                for a, b, other in taken.get((cell[0] + i, cell[1] + j), ()):
                    if (a - x) ** 2 + (b - z) ** 2 < min(gap, other) ** 2:
                        return
        taken.setdefault(cell, []).append((x, z, gap))

    def steps(start, end, size):
        return (start + (i + 0.5) * size for i in range(int((end - start) / size)))

    # The border of the world first.
    for i in range(65):
        t = i / 64
        for x, z in ((west + t * (east - west), south), (west + t * (east - west), north), (west, south + t * (north - south)),
                     (east, south + t * (north - south))):
            add(x, z, 4)

    # Rows along the edge of the cliff and down its wall, far enough from each other to make big plates of rock.
    for past, gap in ((-0.8, 1.6), (0.15, 1.7), (2.2, 2.8), (4.6, 3.2), (7.0, 3.2), (9.2, 3.6), (13, 5)):
        z = south + 1
        while z < north - 1:
            x = LAYOUT["cliff"] - past
            for _ in range(4):
                x += past_the_cliff(x, z) - past
            add(x + (0.7 * wander(z, past, 2.3, 1.0) if past > 1 else 0), z, gap * 0.8)
            z += gap
    # The same for the foot of the mountain.
    for past, gap in ((-0.6, 1.6), (0.2, 1.8), (2.6, 3.0), (5.2, 3.6), (8.5, 4.4)):
        x = west + 1
        while x < east - 1:
            z = LAYOUT["mountain"] + past
            for _ in range(4):
                z += past - past_the_foot(x, z)
            add(x, z + (0.8 * wander(x, past, 2.3, 2.0) if past > 1 else 0), gap * 0.8)
            x += gap

    def slide(x, z, row):
        """Moves a point to where the distance to the dirt is that of the row."""
        for _ in range(3):
            d = dirt_distance(x, z)
            slope = Vector((dirt_distance(x + 0.05, z) - d, dirt_distance(x, z + 0.05) - d)) / 0.05
            if slope.length < 0.2:
                break
            move = slope * ((row - d) / slope.length_squared)
            x, z = x + move.x, z + move.y
        return x, z

    def rows(area, step, offsets, wanted, gaps):
        near = []
        for x in steps(area[0], area[1], step):
            for z in steps(area[2], area[3], step):
                far = dirt_distance(x, z)
                if abs(far) < 0.95 * max(step / 0.55, 1) and past_the_cliff(x, z) < -1 and past_the_foot(x, z) < -1:
                    near.append((x, z, far))
        for row, gap in zip(wanted, gaps):
            for x, z, far in near:
                if abs(far - row) > 0.75 * step + 0.1:
                    continue
                for a, b in offsets:
                    p, q = slide(x + a * step, z + b * step, row)
                    if abs(dirt_distance(p, q) - row) < 0.03 and area[0] < p < area[1] and area[2] < q < area[3]:
                        add(p, q, gap)

    half = LAYOUT["half"]
    # Up to the far side of the river, and a little of the road that nobody reaches.
    walked = (-half["x"], half["x"] + 12, LAYOUT["turnBack"] - 14, half["y"] + 6)
    rows(walked, 0.55, ((-.25, -.25), (.25, .25), (-.25, .25), (.25, -.25)), (0.03, 0.20, -0.08, 0.36, 0.60, -0.35),
         (0.25, 0.25, 0.25, 0.34, 0.36, 0.36))
    for area in ((half["x"] + 12, half["x"] + 40, walked[2], walked[3]), (-30, 60 + half["x"], south, walked[2])):
        rows(area, 1.0, ((0, 0),), (0.5, -0.6), (0.9, 0.9))

    # Open ground: finer where it is steep and people walk.
    for size in (0.55, 1.35):
        for i, x in enumerate(steps(walked[0] - 8, walked[1], size)):
            for j, z in enumerate(steps(walked[2], walked[3], size)):
                x1 = x + 0.35 * size * wander(i * 1.7, j * 1.3, 1, 2.0)
                z1 = z + 0.35 * size * wander(i * 1.3, j * 1.7, 1, 8.0)
                at = Vector((x1, z1))
                steep = any((at - vector(p["center"])).length < 13 and (2.2 < (at - vector(p["center"])).length < 4.4
                                                                         or 0 < -pit_distance(at, p) < 1.2) for p in LAYOUT["pits"])
                if (size > 1 or steep) and past_the_cliff(x1, z1) < -1.2 and past_the_foot(x1, z1) < -1.2:
                    add(x1, z1, 0.38 if steep else 0.75)
    # The rest, only seen from far away.
    size = 6.5
    for i, x in enumerate(steps(west, east, size)):
        for j, z in enumerate(steps(south, north, size)):
            x1 = x + 0.45 * size * wander(i * 1.7, j * 1.3, 1, 2.0)
            z1 = z + 0.45 * size * wander(i * 1.3, j * 1.7, 1, 8.0)
            if west + 1 < x1 < east - 1 and south + 1 < z1 < north - 1:
                add(x1, z1, 3.2 if not inside(x1, z1) else 0.75)
    return [(x, z) for cell in taken.values() for x, z, _ in cell]


def place_mask(x, z):
    """1 where the sand gets wet and -1 on bare rock. ForestGround.shader reads it from the second number of the UV."""
    if past_the_foot(x, z) > 0.1 or 0.0 < past_the_cliff(x, z) < 11:
        return -1.0
    at = Vector((x, z))
    return 1.0 if lake_share(at) < 1.25 or line_distance("river", at) < LAYOUT["riverHalf"] + 2.5 else 0.0


def ground(model):
    """The forest, the river bed, the cliff with the valley below it, and the mountain. Unity cuts it into chunks."""
    points = ground_points()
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
    for vertex, distance, (x, z) in zip(corners, distances, points):
        mask = place_mask(x, z)
        # 0.5 on the edge between grass and dirt, more on the dirt. ForestGround.shader draws the edge there.
        for loop in vertex.link_loops:
            loop[layer].uv = (min(max(0.5 - distance / 4, 0), 1), mask)


def lake(model):
    water(model, vector(LAYOUT["lake"]), lambda at: lake_share(at) < 1.2, True)


def river(model):
    water(model, Vector((0, 0)), lambda at: line_distance("river", at) < LAYOUT["riverHalf"] + 3 and past_the_foot(at.x, at.y) < 3, False)


def water(model, center, covers, finer):
    """A flat sheet with the same triangles as the ground below, each cut in four if the waves have to bend it.

    Its UV says how deep the water is and how far the shore is, in meters, both negative on dry land. ForestWater.shader
    needs them for the color and the foam.
    """
    with bpy.data.libraries.load(os.path.join(ENVIRONMENT, "Ground.blend")) as (_, wanted):
        wanted.meshes = ["Ground"]
    soil, level = wanted.meshes[0], LAYOUT["waterLevel"]
    # Back to Unity's x and z, and how deep the water is there.
    points = [(-v.co.x, -v.co.y, level - v.co.z) for v in soil.vertices]
    # The waves never climb this high over the sand.
    reach = 0.15
    under = [tuple(face.vertices) for face in soil.polygons
             if any(points[i][2] > -reach and covers(Vector(points[i][:2])) for i in face.vertices)]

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
        rings = [(corner(a), corner(b), corner(c))]
        if finer:
            ab, bc, ca = corner(a, b), corner(b, c), corner(c, a)
            rings = [(corner(a), ab, ca), (ab, corner(b), bc), (ca, bc, corner(c)), (ab, bc, ca)]
        for ring in rings:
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
    "River": (ENVIRONMENT, river),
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
