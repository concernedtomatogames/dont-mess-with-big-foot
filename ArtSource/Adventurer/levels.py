"""Adds the levels of detail to a character, for when it is far away. The best level, made by hand, is not touched.

  blender -b --factory-startup FILE.blend -P ArtSource/Adventurer/levels.py -- [--out FILE.blend]

The character's mesh object gets the name <Character>_LOD0, and the others are made from it: simpler meshes with the same
skeleton, material, texture places and expressions. Running it again makes them again, so do it after any change by hand.

A mesh can have a number for each face, called GoneFrom: the first level without it. It is for many small parts that turn into
splinters with few triangles, like curls. Something below them has to take over their shape. 0 keeps the face in all levels.
"""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hands

# The triangles of each level: the share of all of them, and the share of the ones around the eyes and the mouth. Those keep
# more, because a dent in an eye shows from far away.
LEVELS = ((0.40, 1.0), (0.14, 0.45), (0.065, 0.30))
EYES = ("Part_Eye_L", "Part_Eye_R")
GONE_FROM = "GoneFrom"
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def triangles(obj):
    return sum(len(f.vertices) - 2 for f in obj.data.polygons)


def points(data):
    a = np.empty(len(data) * 3)
    data.foreach_get("co", a)
    return a.reshape(-1, 3)


def parts(mesh):
    """The number of the loose part that each point belongs to."""
    parent = list(range(len(mesh.vertices)))

    def first(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for edge in mesh.edges:
        parent[first(edge.vertices[0])] = first(edge.vertices[1])
    return np.array([first(i) for i in range(len(parent))])


def around_eyes_and_mouth(best, part):
    """Which points are the eyes, or skin that moves when they or the mouth close."""
    keys = best.data.shape_keys.key_blocks
    basis = points(keys[0].data)
    moves = {name: np.linalg.norm(points(keys[name].data) - basis, axis=1) > 0.0005 for name in ("Blink_L", "Blink_R", "MouthClosed")}
    skin = part == part[np.argmax(moves["Blink_L"])]
    eyes = {best.vertex_groups[name].index for name in EYES}
    is_eye = np.array([any(g.group in eyes and g.weight > 0.5 for g in v.groups) for v in best.data.vertices])
    return is_eye | (skin & (moves["Blink_L"] | moves["Blink_R"] | moves["MouthClosed"]))


def remove_triangles(obj, faces, share):
    """Simplifies only those faces."""
    chosen = np.zeros(len(obj.data.polygons), bool)
    chosen[faces] = True
    obj.data.vertices.foreach_set("select", np.zeros(len(obj.data.vertices), bool))
    obj.data.edges.foreach_set("select", np.zeros(len(obj.data.edges), bool))
    obj.data.polygons.foreach_set("select", chosen)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    if share > 0:
        bpy.ops.mesh.decimate(ratio=share)
    elif chosen.any():
        bpy.ops.mesh.delete(type="FACE")
    # A part that disappears whole can leave points without triangles.
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.delete_loose()
    bpy.ops.object.mode_set(mode="OBJECT")


def remove_small_parts(obj, level):
    """Takes away the faces that this level no longer has."""
    gone = np.empty(len(obj.data.polygons), np.int32)
    obj.data.attributes[GONE_FROM].data.foreach_get("value", gone)
    remove_triangles(obj, (gone > 0) & (gone <= level), 0)


def simpler(best, share, face_share, level, name):
    """A copy with fewer triangles. Shape keys can't survive that, so they are made again from the ones of the best level."""
    obj = best.copy()
    obj.data = best.data.copy()
    obj.name = obj.data.name = name
    best.users_collection[0].objects.link(obj)
    obj.shape_key_clear()
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    part = parts(best.data)
    face = around_eyes_and_mouth(best, part)
    polygons = [tuple(f.vertices) for f in best.data.polygons]
    # Every triangle remembers where it comes from, because the points get new numbers.
    for title, values in (("part", [part[f[0]] for f in polygons]), ("face", [int(face[list(f)].all()) for f in polygons])):
        obj.data.attributes.new(title, "INT", "FACE").data.foreach_set("value", values)

    def read(title):
        values = np.empty(len(obj.data.polygons), np.int32)
        obj.data.attributes[title].data.foreach_get("value", values)
        return values

    def count(of_face):
        return sum(len(f.vertices) - 2 for f, one in zip(obj.data.polygons, read("face")) if one == of_face)

    if GONE_FROM in obj.data.attributes:
        remove_small_parts(obj, level)
    target = triangles(best) * share
    if face_share < 1:
        remove_triangles(obj, read("face") == 1, face_share)
    remove_triangles(obj, read("face") == 0, (target - count(1)) / count(0))

    keys = best.data.shape_keys.key_blocks
    basis = points(keys[0].data)
    own = points(obj.data.vertices)
    own_part = np.zeros(len(own), np.int32)
    for f, one in zip(obj.data.polygons, read("part")):
        own_part[list(f.vertices)] = one
    # Only from the same part: right behind an eyelid is an eye, which doesn't close.
    trees = {}
    for one in np.unique(own_part):
        faces = [f for f in polygons if part[f[0]] == one]
        trees[one] = (BVHTree.FromPolygons(basis.tolist(), faces), faces)
    places = []
    for p, one in zip(own, own_part):
        tree, faces = trees[one]
        near, _, nearest, _ = tree.find_nearest(Vector(p))
        corners = list(faces[nearest])
        places.append((corners, np.array(poly_3d_calc([Vector(basis[c]) for c in corners], near))))
    obj.shape_key_add(name=keys[0].name, from_mix=False)
    for key in keys[1:]:
        moves = points(key.data) - basis
        after = own + np.array([weights @ moves[corners] for corners, weights in places])
        block = obj.shape_key_add(name=key.name, from_mix=False)
        block.data.foreach_set("co", after.ravel())
        block.value = 0
    for title in ("part", "face"):
        obj.data.attributes.remove(obj.data.attributes[title])
    return obj


def main():
    bpy.context.preferences.filepaths.save_version = 0
    for old in [o for o in bpy.data.objects if o.type == "MESH" and o.name[-5:-1] == "_LOD" and o.name[-1] != "0"]:
        bpy.data.objects.remove(old)
    best = next(o for o in bpy.data.objects if o.type == "MESH" and o.find_armature() is not None)
    name = best.name.removesuffix("_LOD0")
    best.name = name + "_LOD0"
    for key in best.data.shape_keys.key_blocks:
        key.value = 0
    print(best.name, triangles(best), "triangles")
    for i, (share, face_share) in enumerate(LEVELS):
        obj = simpler(best, share, face_share, i + 1, "%s_LOD%d" % (name, i + 1))
        groups = [len(v.groups) for v in obj.data.vertices]
        print(obj.name, triangles(obj), "triangles, bones per point", min(groups), "to", max(groups))
        # Only the best level shows when the file opens.
        obj.hide_set(True)
    for obj in bpy.data.objects:
        if obj.type == "MESH" and obj.name.startswith(name + "_LOD"):
            hands.separate(obj)
    bpy.context.view_layer.objects.active = best
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    out = ARGS[ARGS.index("--out") + 1] if "--out" in ARGS else bpy.data.filepath
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), relative_remap=True)


main()
