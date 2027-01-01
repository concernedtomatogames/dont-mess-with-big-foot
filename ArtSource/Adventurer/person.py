"""Builds a character from its shapes and its paint: one mesh with its textures, on the skeleton that all of them share.

The build.py of a character calls build() with its own parts. The textures are BaseColor, Normal and Roughness for Blender. The game
uses Smoothness, which has it in its alpha channel, and Dyed, white where a garment takes the color of each player.
"""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE]
import body_template  # noqa: E402
import rig  # noqa: E402
import textures  # noqa: E402

FOLDER = os.path.abspath(os.path.join(HERE, "..", "..", "Assets", "Meshes", "Characters", "Photographer"))
LIMIT = 15000
GAME_SIZE = 1024
LOOSE = "Loose"     # a number for each point, to find the clothes that need other weights
GONE_FROM = "GoneFrom"      # a number for each face, see levels.py


def save_image(name, pixels, path):
    image = bpy.data.images.new(name, pixels.shape[1], pixels.shape[0], alpha=True)
    image.colorspace_settings.name = "Non-Color"
    image.alpha_mode = "CHANNEL_PACKED"
    image.pixels.foreach_set(pixels.astype(np.float32).ravel())
    image.filepath_raw, image.file_format = path, "PNG"
    image.save()
    bpy.data.images.remove(image)


def smaller(a):
    """To the size of the game's extra textures, by averaging."""
    k = max(a.shape[0] // GAME_SIZE, 1)
    return a[:a.shape[0] // k * k, :a.shape[1] // k * k].reshape(a.shape[0] // k, k, a.shape[1] // k, k, -1).mean(axis=(1, 3))


def dress(obj, part, name, paint, folder, size, draft):
    """Paints the character, and then the two textures that only the game needs."""
    openness = textures.shade(part, 10 if draft else 40)
    textures.shade = lambda *_: openness
    textures.dress(obj, part, name, folder, size, paint.pattern, paint.SHARE, tight=not draft)
    if draft:
        return
    rough = np.empty(size * size * 4, np.float32)
    bpy.data.images[name + "_Roughness"].pixels.foreach_get(rough)
    rough = smaller(rough.reshape(size, size, 4)[..., :1])
    save_image("Smoothness", np.concatenate([np.zeros((*rough.shape[:2], 3)), 1 - rough], axis=2), "%s/%s_Smoothness.png" % (folder, name))
    # mask() decides it for each pixel, so stripes and linings can keep their color.
    textures.COLOR["Skin"] = "000000"       # the background
    mesh = obj.data
    pattern = mesh.uv_layers.new(name="Pattern")    # dress() removes it, and the mask doesn't need it
    white = smaller(textures.paint(obj, part, size, paint.mask)[0] ** 2.2)
    mesh.uv_layers.remove(pattern)
    save_image("Dyed", np.concatenate([white, np.ones((*white.shape[:2], 1))], axis=2), "%s/%s_Dyed.png" % (folder, name))


def put_on_skeleton(path, reweigh, female):
    """The weights of rig.py, and then reweigh(table, loose, points, bones) changes the ones of clothes far from the body."""
    nearest = rig.character_weights

    def weights(obj, template, names):
        table = nearest(obj, template, names)
        if LOOSE not in obj.data.attributes:
            sys.exit("The mesh has lost its attribute " + LOOSE)
        loose = np.empty(len(table), np.int32)
        obj.data.attributes[LOOSE].data.foreach_get("value", loose)
        reweigh(table, loose, rig.points(obj.data), names)
        return table
    rig.character_weights = weights
    rig.main([path, "--replace"] + (["--female"] if female else []))


def build(args, name, make, paint, loose, gone_from, reweigh, female=False):
    """`loose` gives a number to the materials whose points need other weights, and `gone_from` says which disappear far away."""
    if "--weights" in args:
        put_on_skeleton(os.path.abspath(args[args.index("--weights") + 1]), reweigh, female)
        return
    folder = os.path.abspath(args[args.index("--out") + 1] if "--out" in args else FOLDER).replace("\\", "/")
    size = int(args[args.index("--size") + 1]) if "--size" in args else 2048
    path = "%s/%s.blend" % (folder, name)
    if os.path.exists(path) and "--force" not in args:
        sys.exit(path + " exists and may have been edited by hand. Use --force or another folder with --out.")
    os.makedirs(folder, exist_ok=True)
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.scene.unit_settings.system = "METRIC"
    part = make()
    print(name, part.triangles(), "triangles")
    if part.triangles() >= LIMIT:
        sys.exit("Too many triangles")
    colors = {one: bpy.data.materials.new("paint_" + one) for one in sorted(set(part.mat))}
    obj = body_template.to_object(part, name, colors)
    kind = np.zeros(len(part.v), np.int32)
    for f, one in zip(part.f, part.mat):
        if one in loose:
            kind[list(f)] = loose[one]
    obj.data.attributes.new(LOOSE, "INT", "POINT").data.foreach_set("value", kind)
    obj.data.attributes.new(GONE_FROM, "INT", "FACE").data.foreach_set("value", [gone_from.get(one, 0) for one in part.mat])
    dress(obj, part, name, paint, folder, size, "--draft" in args)
    for one in colors.values():
        bpy.data.materials.remove(one)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=path)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=path)
    put_on_skeleton(path, reweigh, female)
