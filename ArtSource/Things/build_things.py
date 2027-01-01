"""Makes the .blend files of the small things, in Assets/Meshes/Interactables, and of the garden, in Assets/Meshes/Environment.

Run headless from the repository root, after paint_things.py:
  blender -b --factory-startup -P ArtSource/Things/build_things.py -- [NAME ...] [--force] [--render FOLDER]

It never replaces a file that it already made unless --force says so, because they are meant to be edited by hand. With --render
it only saves pictures.
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import garden  # noqa: E402
import looks  # noqa: E402
import things  # noqa: E402


CARRIED = ("WateringCan", "Spoon", "Basket")    # There is no floor under them.
FAR = {"Toy": .12, "Banana": .12, "Treat": .12, "Cutout": .6, "Garden": .6}   # How near something must be to take light away.


def finish(name, kit):
    return kit.finish(name, looks.material, None, FAR.get(name.split("_")[0], .35), .5, name not in CARRIED)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    folder = None
    if "--render" in arguments:
        at = arguments.index("--render")
        folder = arguments[at + 1]
        arguments = arguments[:at] + arguments[at + 2:]
    for name in [one for one in arguments if one != "--force"] or [*things.MODELS, "Garden"]:
        path = os.path.join(ROOT, "Assets", "Meshes", "Environment" if name == "Garden" else "Interactables", name + ".blend")
        if folder is None and os.path.exists(path) and "--force" not in arguments:
            print("KEPT", path)
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        # Only the garden is big enough for a second level of detail.
        kits = [garden.make(), garden.make(False)] if name == "Garden" else [things.MODELS[name]()]
        made = []
        for number, kit in enumerate(kits):
            obj = finish(name if len(kits) == 1 else f"{name}_LOD{number}", kit)
            obj["made"] = "ArtSource/Things/build_things.py"
            made.append(obj)
        print("MADE", name, [looks.triangles(obj) for obj in made], "triangles")
        for number, obj in enumerate(made):
            obj.hide_set(number > 0)
            obj.hide_render = number > 0
        if folder:
            for obj in made:
                for one in made:
                    one.hide_render = one is not obj
                looks.render(folder, obj.name, [obj])
            if name == "Garden":
                for obj in made:
                    obj.hide_render = obj is not made[0]
                looks.shoot(os.path.join(folder, "Garden-close.png"), (1.6, -3.6, 1.6), (.5, 0, .45), 30)
        else:
            looks.save(path)


main()
