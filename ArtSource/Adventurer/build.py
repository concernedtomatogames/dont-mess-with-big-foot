"""Made the first version of the shared human body and of the adventurer, each one a single mesh with its textures.

The .blend files have been edited since, by hand and by the agent, so they are the originals now: edit them, don't rebuild
them. This script won't replace a .blend that exists. Use --out to build somewhere else, for example for a new character.

Run headless from the repository root, once per model:
  blender -b --factory-startup -P ArtSource/Adventurer/build.py -- template|adventurer [--out FOLDER] [--size PIXELS]
Or run load(kind) inside an open Blender to put the model in the current file without saving it.

Shape keys: Blink_L, Blink_R, MouthClosed, Fear, Calm. The model itself has its mouth open.
Vertex groups say which part a point belongs to: Head, Jaw, Eye_L, Eye_R, Body, Arm_L, Hand_L, Leg_L and so on.
Afterwards, rig.py gives the new character the skeleton they all share, and poses.py takes pictures to check it.
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import adventurer  # noqa: E402
import body_template  # noqa: E402
import textures  # noqa: E402

FOLDER = os.path.join(HERE, "..", "..", "Assets", "Meshes", "Characters", "Photographer")
KINDS = {"template": ("BodyTemplate", 1024), "adventurer": ("Adventurer", 2048)}
LIMIT = 15000


def load(kind, folder=FOLDER, size=None):
    """Adds the model to the current scene, replacing an earlier version of it."""
    name, normal_size = KINDS[kind]
    if kind == "template":
        part = body_template.head_assembled().add(body_template.body_part())
    else:
        part = adventurer.adventurer()
    if part.triangles() >= LIMIT:
        raise ValueError("%s has %d triangles" % (name, part.triangles()))
    old = bpy.data.objects.get(name)
    if old:
        bpy.data.objects.remove(old)
    old = bpy.data.meshes.get(name)
    if old and not old.users:
        bpy.data.meshes.remove(old)
    colors = {m: bpy.data.materials.new("paint_" + m) for m in set(part.mat)}
    obj = body_template.to_object(part, name, colors)
    textures.dress(obj, part, name, os.path.abspath(folder).replace("\\", "/"), size or normal_size)
    for one in colors.values():
        bpy.data.materials.remove(one)
    print(name, part.triangles(), "triangles")
    return obj


def main(args):
    kind = args[0]
    folder = os.path.abspath(args[args.index("--out") + 1] if "--out" in args else FOLDER)
    size = int(args[args.index("--size") + 1]) if "--size" in args else None
    path = os.path.join(folder, KINDS[kind][0] + ".blend")
    if os.path.exists(path):
        sys.exit(path + " exists and may have been edited by hand. Choose another folder with --out.")
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    load(kind, folder, size)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=path)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=path)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
