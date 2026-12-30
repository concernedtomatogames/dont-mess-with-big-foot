"""Turns the delivered cups into .blend files with the colors of the palette, one object for each level of detail:

    blender -b --factory-startup -P ArtSource/Yogurt/cups.py

The shapes are Santiago's, from yogurt.fbx and yogurt_empty.fbx. The .blend files are the originals from then on, so this
doesn't touch the ones that exist, unless it gets "-- --replace".
"""
import json
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
FOLDER = os.path.join(HERE, "..", "..", "Assets", "Meshes", "Interactables")


def linear(text):
    channels = [int(text[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels] + [1]


def find(tree, name):
    if isinstance(tree, dict):
        if isinstance(tree.get(name), str):
            return tree[name]
        for value in tree.values():
            found = find(value, name)
            if found:
                return found
    return None


def convert(source, target):
    path = os.path.abspath(os.path.join(FOLDER, target + ".blend"))
    if os.path.exists(path) and "--replace" not in sys.argv:
        print(path, "exists, left alone")
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(FOLDER, source + ".fbx"))
    with open(os.path.join(HERE, "..", "Forest", "palette.json"), encoding="utf8") as file:
        palette = json.load(file)
    materials = {}
    for name, color, rough in (("Pot", "cap", 0.55), ("Yogurt", "yogurt", 0.3)):
        material = bpy.data.materials.new(name)
        material.use_nodes = True
        shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value = linear(find(palette, color))
        shader.inputs["Roughness"].default_value = rough
        materials[name] = material
    parts = sorted((one for one in bpy.data.objects if one.type == "MESH"), key=lambda one: one.name)
    for i, part in enumerate(parts):
        world = part.matrix_world.copy()
        part.parent = None
        part.data.transform(world)
        part.matrix_world.identity()
        bottom = min(v.co.z for v in part.data.vertices)
        for v in part.data.vertices:
            v.co.z -= bottom
        for slot in part.material_slots:
            slot.material = materials["Pot" if "pot" in slot.material.name else "Yogurt"]
        part.name = part.data.name = "%s_LOD%d" % (target, i)
        # Only the best one in view when the file opens.
        part.hide_set(i > 0)
        print(part.name, len(part.data.polygons), "faces", [round(d, 3) for d in part.dimensions])
    for one in [one for one in bpy.data.objects if one.type != "MESH"]:
        bpy.data.objects.remove(one)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=path)


convert("yogurt", "YogurtCup")
convert("yogurt_empty", "YogurtCupEmpty")
