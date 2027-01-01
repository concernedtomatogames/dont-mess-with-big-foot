"""Makes Birdwatcher.blend, one mesh with its textures, without skeleton yet.

Run headless from the repository root, one after another. --force replaces a file that exists, and loses what was changed in it by
hand. --out builds somewhere else, and --size makes smaller textures, to try things:
  blender -b --factory-startup -P ArtSource/Birdwatcher/build.py -- [--force] [--out FOLDER] [--size PIXELS]
  blender -b --factory-startup -P ArtSource/Adventurer/rig.py -- Assets/Meshes/Characters/Photographer/Birdwatcher.blend --female
  blender -b --factory-startup Assets/Meshes/Characters/Photographer/Birdwatcher.blend -P ArtSource/Adventurer/levels.py
  python ArtSource/Adventurer/game_masks.py Birdwatcher
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Adventurer")]
sys.dont_write_bytecode = True

import birdwatcher  # noqa: E402
import body_template  # noqa: E402
import paint  # noqa: E402
import textures  # noqa: E402

NAME = "Birdwatcher"
LIMIT = 15000


def main(args):
    def option(name, other):
        return args[args.index(name) + 1] if name in args else other

    folder = os.path.abspath(option("--out", os.path.join(HERE, "../../Assets/Meshes/Characters/Photographer")))
    path = os.path.join(folder, NAME + ".blend")
    if os.path.exists(path) and "--force" not in args:
        sys.exit("Birdwatcher.blend exists. Edit it, or add --force to make it again.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    part = birdwatcher.birdwatcher()
    print(NAME, part.triangles(), "triangles")
    if part.triangles() >= LIMIT:
        sys.exit("Too many triangles")
    bpy.ops.wm.save_as_mainfile(filepath=path)      # so that the textures get paths next to it
    colors = {m: bpy.data.materials.new("paint_" + m) for m in set(part.mat)}
    obj = body_template.to_object(part, NAME, colors)
    textures.dress(obj, part, NAME, folder.replace("\\", "/"), int(option("--size", 2048)), paint.pattern, paint.SHARE, "Quilt", tight=False)
    for one in colors.values():
        bpy.data.materials.remove(one)
    obj["made"] = "ArtSource/Birdwatcher/build.py"
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile()
    print("MADE", path)


main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
