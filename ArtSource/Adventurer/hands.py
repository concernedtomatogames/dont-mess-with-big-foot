"""Gives the hands of a character their own place in its list of materials, so that the game can leave them out under gloves.

  blender -b --factory-startup -P ArtSource/Adventurer/hands.py -- Adventurer Birdwatcher

It is still one mesh with one texture: the second material is a copy of the first one. It changes nothing else of the model, and
running it again is harmless. levels.py does it too, so it is only needed for a character whose hands changed by hand.
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
FOLDER = os.path.join(HERE, "..", "..", "Assets", "Meshes", "Characters", "Photographer")
SUFFIX = "_Hands"


def separate(obj):
    """The faces of the hands, with the ring that joins each one to its sleeve: what covers the hands covers it too."""
    mesh = obj.data
    own = {g.index for g in obj.vertex_groups if g.name in ("Part_Hand_L", "Part_Hand_R")}
    points = {v.index for v in mesh.vertices if any(g.group in own and g.weight > .5 for g in v.groups)}
    skin = mesh.materials[0]
    name = skin.name + SUFFIX
    hands = bpy.data.materials.get(name) or skin.copy()
    hands.name = name
    if name not in mesh.materials:
        mesh.materials.append(hands)
    place = mesh.materials.find(name)
    count = 0
    for face in mesh.polygons:
        is_hand = any(i in points for i in face.vertices)
        face.material_index = place if is_hand else 0
        count += is_hand
    return count


def main():
    for name in sys.argv[sys.argv.index("--") + 1:]:
        path = os.path.abspath(os.path.join(FOLDER, name + ".blend"))
        bpy.ops.wm.open_mainfile(filepath=path)
        bpy.context.preferences.filepaths.save_version = 0
        for obj in bpy.data.objects:
            if obj.type == "MESH":
                print(obj.name, separate(obj), "faces of the hands, of", len(obj.data.polygons))
        bpy.ops.wm.save_as_mainfile(filepath=path, relative_remap=True)


if __name__ == "__main__":
    main()
