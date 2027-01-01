"""Makes Studio.blend, the room where the photographers meet. It has no level of detail for far away: nobody sees it from there.

Run headless from the repository root, after paint_studio.py:
  blender -b --factory-startup -P ArtSource/Studio/build_studio.py -- [--force] [--render FOLDER]

It never replaces a file that it already made unless --force says so, because it is meant to be edited by hand.
"""
import math
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path[:0] = [HERE]
import studio  # noqa: E402
import looks  # noqa: E402


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    folder = arguments[arguments.index("--render") + 1] if "--render" in arguments else None
    path = os.path.join(ROOT, "Assets", "Meshes", "Environment", "Studio.blend")
    if folder is None and os.path.exists(path) and "--force" not in arguments:
        print("KEPT", path)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    obj = studio.make().finish("Studio", looks.material, None, 1.0, .40)
    obj["made"] = "ArtSource/Studio/build_studio.py"
    print("MADE Studio", looks.triangles(obj), "triangles", [m.name for m in obj.data.materials])
    if not folder:
        looks.save(path)
        return
    scene = bpy.context.scene
    looks.light(scene, 2.2, 1.0)
    lamp = bpy.data.objects.new("Lamp", bpy.data.lights.new("Lamp", "POINT"))
    lamp.data.energy, lamp.data.color, lamp.location = 55, (1, .82, .58), (-.3, .2, 2.1)
    scene.collection.objects.link(lamp)
    camera = looks.camera(scene, 1280, 720)
    camera.data.sensor_fit = "VERTICAL"
    lens = camera.data.sensor_height / 2 / math.tan(math.radians(studio.ANGLE / 2))
    v = studio.VIEW
    for number, (place, at, zoom) in enumerate(((v, v + studio.AHEAD, lens), ((1.9, 1.7, -2.2), (-1.5, .95, 1.6), 15), ((.4, 1.5, -.6), (-2.5, .75, -.6), 20))):
        looks.shoot(os.path.join(folder, f"Studio-{number}.png"), (-place[0], -place[2], place[1]), (-at[0], -at[2], at[1]), zoom)


main()
