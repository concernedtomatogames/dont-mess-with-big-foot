"""Turns around the parts of a model that are inside out, such as a wheel you can see into. It doesn't change any shape.

A part is inside out when the space its faces enclose, seen from its middle, is negative. Run from the repository root:
  blender -b --factory-startup -P ArtSource/Props/fix_inside_out.py -- FILE... [--save]
Without --save it only says what it finds. InsideOutTests looks for the same in Unity.
"""
import sys
from collections import Counter

import bmesh
import bpy
from mathutils import Vector

# Of the space a part encloses, compared with its surface. A ball has 0.094, and a flat panel 0.
CLOSED_LIMIT = -0.001
# An open part can bend inwards and be right, like a scrap of moss or bark.
OPEN_LIMIT = -0.045
FEWEST_FACES = 6


def place(corner):
    return tuple(round(x, 4) for x in corner.co)


def parts(mesh):
    """Faces that share corners. Two corners in the same place count as one, because hard edges have their own."""
    near = {}
    for face in mesh.faces:
        for corner in face.verts:
            near.setdefault(place(corner), []).append(face)
    left = set(mesh.faces)
    while left:
        part, waiting = [], [left.pop()]
        while waiting:
            face = waiting.pop()
            part.append(face)
            for corner in face.verts:
                for other in near[place(corner)]:
                    if other in left:
                        left.remove(other)
                        waiting.append(other)
        yield part


def is_closed(part):
    edges = Counter(frozenset((place(a), place(b))) for face in part for a, b in zip(face.verts, [*face.verts[1:], face.verts[0]]))
    return all(count % 2 == 0 for edge, count in edges.items() if len(edge) == 2)


def fullness(part):
    corners = [corner.co for face in part for corner in face.verts]
    middle = sum(corners, Vector()) / len(corners)
    space = sum((face.verts[0].co - middle).dot((face.verts[i].co - middle).cross(face.verts[i + 1].co - middle)) / 6
                for face in part for i in range(1, len(face.verts) - 1))
    surface = sum(face.calc_area() for face in part)
    return space / surface ** 1.5 if surface > 1e-7 else 0.0


def is_inside_out(part):
    return len(part) >= FEWEST_FACES and fullness(part) < (CLOSED_LIMIT if is_closed(part) else OPEN_LIMIT)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:]
    for path in [a for a in arguments if a != "--save"]:
        bpy.ops.wm.open_mainfile(filepath=path)
        found = 0
        for data in bpy.data.meshes:
            mesh = bmesh.new()
            mesh.from_mesh(data)
            wrong = [part for part in parts(mesh) if is_inside_out(part)]
            if wrong:
                places = [tuple(round(x, 2) for x in part[0].calc_center_median()) + (len(part), round(fullness(part), 3)) for part in wrong]
                print("INSIDE OUT", path, data.name, len(wrong), "parts", places[:6])
                bmesh.ops.reverse_faces(mesh, faces=[face for part in wrong for face in part])
                mesh.to_mesh(data)
                found += len(wrong)
            mesh.free()
        if found and "--save" in arguments:
            bpy.context.preferences.filepaths.save_version = 0
            bpy.ops.wm.save_mainfile(compress=True)
            print("SAVED", path)


main()
