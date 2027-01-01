"""Takes the glasses off Birdwatcher.blend, in every level of detail, because since 4.18 they are a pair that anyone can wear: see
ArtSource/Glasses. It was run once. What was changed in the file by hand stays as it was, and building her again gives her without them.

Run headless from the repository root:
  blender -b --factory-startup Assets/Meshes/Characters/Photographer/Birdwatcher.blend -P ArtSource/Birdwatcher/take_off_glasses.py
"""
import bpy
import bmesh


def loose_parts(mesh):
    left = set(mesh.verts)
    while left:
        part, edge = set(), [left.pop()]
        while edge:
            v = edge.pop()
            part.add(v)
            for e in v.link_edges:
                other = e.other_vert(v)
                if other in left:
                    left.remove(other)
                    edge.append(other)
        yield part


def is_of_glasses(part):
    """The rims, the arms and the bridge. Nothing else of her is thin and at the height of her eyes."""
    low, top = ([f(v.co[a] for v in part) for a in range(3)] for f in (min, max))
    rim = low[2] > 1.39 and top[2] < 1.55 and top[1] < -.13 and top[0] - low[0] > .11 and low[0] * top[0] > 0
    arm = low[2] > 1.45 and top[2] < 1.50 and top[1] - low[1] > .12 and top[0] - low[0] < .05
    bridge = low[2] > 1.47 and top[2] < 1.515 and top[1] < -.165 and low[0] < -.03 and top[0] > .03
    return rim or arm or bridge


for obj in [o for o in bpy.data.objects if o.type == "MESH"]:
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    gone = [part for part in loose_parts(mesh) if is_of_glasses(part)]
    print(obj.name, "without", len(gone), "parts,", sum(len(part) for part in gone), "points")
    bmesh.ops.delete(mesh, geom=[v for part in gone for v in part], context="VERTS")
    mesh.to_mesh(obj.data)
    mesh.free()

bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_mainfile()
