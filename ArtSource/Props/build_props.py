"""Creates the gray-box models as .blend files, which Unity imports directly.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Props/build_props.py -- [NAME ...] [--force]

Without names it makes every model that doesn't exist yet. The .blend files are meant to be edited by hand later, so it
never replaces one unless --force says so.
After it, run Tools > Big Foot > Rebuild Game Scene in Unity if the ground or a size changed.
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from blendkit import Model  # noqa: E402
from mathutils import Vector, noise  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ENVIRONMENT = os.path.join(ROOT, "Assets", "Meshes", "Environment")
CHARACTERS = os.path.join(ROOT, "Assets", "Meshes", "Characters")
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "layout.json"), encoding="utf-8") as file:
    LAYOUT = json.load(file)

# Unity shares one material for each name, so the same name must have the same color everywhere.
GRASS = ("Grass", (0.27, 0.50, 0.13))
DIRT = ("Dirt", (0.55, 0.40, 0.25))
WATER = ("Water", (0.20, 0.55, 0.72), 0.15)
ROCK = ("Rock", (0.52, 0.51, 0.50))
LEAVES = ("Tree", (0.30, 0.56, 0.20))  # Unity paints each tree with a color from the gradient.
BUSH = ("Bush", (0.20, 0.42, 0.12))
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


def ground_height(x, z):
    at = Vector((x, z))
    # Gentle bumps, flat around every place so nothing floats or sinks.
    flat = min(share(9, 18, (at - vector(LAYOUT[place])).length) for place in ("cabin", "van"))
    flat = min(flat, share(1.1, 1.7, lake_share(at)))
    for pit in LAYOUT["pits"]:
        flat = min(flat, share(4, 13, (at - vector(pit["center"])).length))
    bumps = noise.noise(Vector((x * 0.045 + 7, z * 0.045 + 7, 0))) * 1.6
    return bumps * smooth(flat) - pit_drop(at) - 1.2 * smooth(share(1.0, 0.7, lake_share(at)))


def ground_material(x, z):
    at = Vector((x, z))
    bare = abs(z - LAYOUT["roadY"]) < 2.5 or path_distance(at) < 1.4 or pit_drop(at) > 0.3
    return DIRT if bare else GRASS


def ground(model):
    half = vector(LAYOUT["half"]) + Vector((1, 1)) * LAYOUT["edgeWidth"]
    model.surface(ground_height, (-half.x, half.x), (-half.y, half.y), 1.25, ground_material)


def lake(model):
    half = vector(LAYOUT["lakeHalf"]) * 1.02
    model.cone((0, -0.05, 0), (0, 0, 0), 1, 1, WATER, sides=40)
    for vertex in model.mesh.verts:
        vertex.co.x *= half.x
        vertex.co.y *= half.y


# ---------------------------------------------------------------- forest

def pine(model):
    model.cone((0, -0.5, 0), (0, 2.6, 0), 0.26, 0.2, LEAVES, sides=6)
    model.cone((0, 2.1, 0), (0, 5.0, 0), 1.9, 0.5, LEAVES)
    model.cone((0, 4.0, 0), (0, 6.5, 0), 1.45, 0.3, LEAVES)
    model.cone((0, 5.7, 0), (0, 8.1, 0), 1.0, 0.0, LEAVES)


def round_tree(model):
    model.cone((0, -0.5, 0), (0, 3.6, 0), 0.3, 0.2, LEAVES, sides=6)
    model.blob((0, 4.6, 0), (2.0, 1.8, 2.0), LEAVES, roughness=0.5, seed=1)
    model.blob((0.9, 5.8, 0.4), (1.3, 1.2, 1.3), LEAVES, roughness=0.4, seed=2)


def bush(model):
    model.blob((0, 0.5, 0), (1.0, 0.85, 0.9), BUSH, roughness=0.5, seed=3)
    model.blob((0.8, 0.35, 0.3), (0.7, 0.6, 0.7), BUSH, roughness=0.5, seed=4)


def rock(seed):
    # Size 1, for Unity to stretch.
    return lambda model: model.blob((0, 0, 0), (1, 1, 1), ROCK, roughness=0.75, seed=seed)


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
    "Pine": (ENVIRONMENT, pine),
    "RoundTree": (ENVIRONMENT, round_tree),
    "Bush": (ENVIRONMENT, bush),
    "Rock1": (ENVIRONMENT, rock(11)),
    "Rock2": (ENVIRONMENT, rock(12)),
    "Rock3": (ENVIRONMENT, rock(13)),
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
