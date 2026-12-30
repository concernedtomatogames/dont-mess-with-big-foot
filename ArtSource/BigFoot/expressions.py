"""Adds Bigfoot's expressions to his .blend as shape keys, on every level of detail.

Run headless from the repository root:
  blender -b --factory-startup Assets/Meshes/Characters/BigFoot/BigFoot.blend -P ArtSource/BigFoot/expressions.py -- [--out FILE]

It only touches the shape keys below and, in the texture, the skin hidden behind his eyes. Any other change made by hand
stays. Running it again makes those keys again. build_bigfoot.py also uses it for a new model.

  Mad    slanted eyes under a heavy brow, and a mouth with its corners down. For chases and throws.
  Blink  the eyes sink into his head, and leave flat skin.
"""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True

import shapes as sh  # noqa: E402
from shapes import normalize, smoothstep, v  # noqa: E402

BLINK_DEPTH = 0.034     # the eyes rise 1 cm out of the skin, and their rim is 2 cm inside


def islands(mesh, count):
    """The points of each part of the mesh that isn't connected to the rest."""
    parent = list(range(count))

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for e in mesh.edges:
        a, b = e.vertices
        parent[root(a)] = root(b)
    groups = {}
    for i in range(count):
        groups.setdefault(root(i), []).append(i)
    return [np.array(g) for g in groups.values()]


def find_face(mesh, p):
    """Which points are his skin and mouth, and which are his eyes."""
    skin, eyes = np.zeros(len(p), dtype=bool), np.zeros(len(p), dtype=bool)
    for own in islands(mesh, len(p)):
        low, high = p[own].min(axis=0), p[own].max(axis=0)
        if len(own) < 40 or low[2] < 2.15 or high[1] > -0.14 or np.abs(p[own, 0]).max() > 0.32:
            continue        # a lock of fur, an ear or the rest of the body
        middle = (low + high) / 2
        at_eye = np.hypot(abs(middle[0]) - sh.EYE_AT[0], middle[2] - sh.EYE_AT[1]) < 0.015
        (eyes if at_eye and high[0] - low[0] < 0.10 else skin)[own] = True
    return skin, eyes


def mad_mouth(t):
    """Upper and lower edge of the mouth, like sh.mouth."""
    return 2.392 - 0.098 * t ** 2, 2.318 - 0.024 * np.abs(t) ** 2.4


def lid(x):
    """The height of the edge of his brow over the eyes, low between them. x: distance to the middle."""
    return 2.632 + 0.44 * np.sqrt(x ** 2 + 0.018 ** 2)


def on_surface(before, after):
    """Moves points in or out until they are as far from the smooth face as they were."""
    depth = sh.face_plain(before)
    for _ in range(12):
        after = after - (sh.face_plain(after) - depth)[:, None] * sh.gradient(sh.face_plain, after) * 0.8
    return after


def mad_skin(p):
    x, z = np.abs(p[:, 0]), p[:, 2]
    front = smoothstep(-0.26, -0.40, p[:, 1])
    upper_front = smoothstep(-0.24, -0.33, p[:, 1])
    out = p.copy()
    # The mouth: the skin around it follows its edges, less and less.
    t = np.clip(p[:, 0] / sh.MOUTH_HALF, -1, 1)
    upper, lower = sh.mouth(t)
    upper_mad, lower_mad = mad_mouth(t)
    inside = np.clip((z - lower) / np.maximum(upper - lower, 1e-4), 0, 1)
    move = (lower_mad - lower) * (1 - inside) + (upper_mad - upper) * inside
    away = np.hypot(np.maximum(np.maximum(z - upper, lower - z), 0), np.maximum(x - sh.MOUTH_HALF, 0))
    near = smoothstep(0.105, 0.0, away) * front
    out[:, 2] += move * near
    out[:, 0] *= 1 - 0.13 * near
    # The brow: the forehead slides down over the eyes, most of all in the middle.
    edge = lid(x)
    forehead = smoothstep(-0.005, 0.090, z - edge) * smoothstep(2.815, 2.755, z) * smoothstep(0.215, 0.13, x)
    out[:, 2] -= forehead * (0.040 - 0.10 * np.minimum(x, 0.15)) * upper_front
    moved = np.abs(out - p).max(axis=1) > 1e-5
    out[moved] = on_surface(p[moved], out[moved])
    height = out[:, 2] - edge
    ridge = smoothstep(-0.008, 0.024, height) * smoothstep(0.085, 0.030, height) * smoothstep(0.190, 0.115, x)
    out[:, 1] -= 0.030 * ridge * upper_front
    return out


def mad_eyes(p):
    """The top of each eye goes down to the slanted edge of the brow."""
    seat, out = sh.eye_seat()
    x = np.abs(p[:, 0])
    half = np.sqrt(np.maximum(sh.EYE_RADIUS ** 2 - (x - sh.EYE_AT[0]) ** 2, 0))
    low, high = seat[2] - half, seat[2] + half
    top = np.clip(lid(x) + 0.004, low, high)
    share = np.where(high - low > 1e-4, (top - low) / np.maximum(high - low, 1e-4), 1)
    moved = p.copy()
    moved[:, 2] = low + (p[:, 2] - low) * share
    # Along the flat skin around the eye, which leans back.
    moved[:, 1] += (moved[:, 2] - p[:, 2]) * -out[2] / out[1]
    return moved


def in_front(eye, skin, faces):
    """Moves an eye forward until the skin doesn't cover it. The skin of the far levels has few points and cuts corners."""
    tree = BVHTree.FromPolygons(skin.tolist(), faces)
    covered = 0.0
    for q in eye[eye[:, 1] < eye[:, 1].min() + 0.016]:     # without the rim that goes into his head
        hit = tree.ray_cast(Vector((q[0], -0.9, q[2])), Vector((0, 1, 0)))[0]
        if hit is not None:
            covered = max(covered, q[1] - hit.y + 0.001)
    return eye - v(0, min(covered, 0.03), 0)


def clean_skin_under_eyes(obj):
    """Paints the shade that the bake left behind his eyes like the skin around them. It shows when he blinks."""
    mesh = obj.data
    p = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", p)
    p = p.reshape(-1, 3)
    skin, _ = find_face(mesh, p)
    node = next(n for n in obj.data.materials[0].node_tree.nodes if n.type == "TEX_IMAGE" and "BaseColor" in n.image.name)
    image, size = node.image, node.image.size[0]
    a = np.empty(size * size * 4, dtype=np.float32)
    image.pixels.foreach_get(a)
    a = a.reshape(size, size, 4)
    layer = mesh.uv_layers["UVMap"].data
    distance = np.full((size, size), 9.0)     # from the middle of the nearest eye, whose radius is 1
    angle = np.zeros((size, size))
    side = np.zeros((size, size))
    mesh.calc_loop_triangles()
    for t in mesh.loop_triangles:
        corners = p[list(t.vertices)]
        near = np.hypot(np.abs(corners[:, 0]) - sh.EYE_AT[0], corners[:, 2] - sh.EYE_AT[1]).min() < 0.11
        if not skin[t.vertices[0]] or not near or corners[:, 1].max() > -0.30:
            continue
        uv = np.array([layer[l].uv for l in t.loops]) * size - 0.5
        x0, y0 = np.floor(uv.min(axis=0)).astype(int)
        x1, y1 = np.ceil(uv.max(axis=0)).astype(int) + 1
        gx, gy = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
        turn = np.linalg.inv(np.vstack([uv.T, np.ones(3)]))
        w = np.stack([gx, gy, np.ones_like(gx)], axis=-1) @ turn.T
        inside = (w > -1e-3).all(axis=-1)
        at = w[inside] @ corners
        dx, dz = np.abs(at[:, 0]) - sh.EYE_AT[0], at[:, 2] - sh.EYE_AT[1]
        rows, columns = gy[inside], gx[inside]
        distance[rows, columns] = np.hypot(dx, dz) / sh.EYE_RADIUS
        angle[rows, columns] = np.arctan2(dz, dx)
        side[rows, columns] = np.sign(at[:, 0])
    for one in (-1, 1):
        mine = side == one
        around = mine & (distance > 1.30) & (distance < 1.55)
        under = mine & (distance < 1.30)
        print("skin around the eye", a[around].mean(axis=0).round(3), "and under it", a[mine & (distance < 0.8)].mean(axis=0).round(3))
        if a[mine & (distance < 0.8), 0].mean() > a[around, 0].mean() - 0.03:
            continue        # it is clean already
        # A plane through the colors around it, with a soft edge.
        rows, columns = np.nonzero(around)
        fit = np.linalg.lstsq(np.column_stack([rows, columns, np.ones(len(rows))]), a[around][:, :3], rcond=None)[0]
        rows, columns = np.nonzero(under)
        clean = np.column_stack([rows, columns, np.ones(len(rows))]) @ fit
        much = smoothstep(1.28, 1.10, distance[under])[:, None]
        a[rows, columns, :3] = a[rows, columns, :3] * (1 - much) + clean * much
        a[rows, columns, 3] = a[rows, columns, 3] * (1 - much[:, 0]) + a[around][:, 3].mean() * much[:, 0]
        image.pixels.foreach_set(a.ravel())
        image.update()
        image.file_format = "PNG"
        image.save()


def add_expressions(obj):
    mesh = obj.data
    if mesh.shape_keys is None:
        obj.shape_key_add(name="Basis", from_mix=False)
    keys = mesh.shape_keys.key_blocks
    p = np.empty(len(mesh.vertices) * 3)
    keys[0].data.foreach_get("co", p)
    p = p.reshape(-1, 3)
    skin, eyes = find_face(mesh, p)
    if not skin.any() or not eyes.any():
        raise ValueError(obj.name + " has no face")
    mad, blink = p.copy(), p.copy()
    mad[skin], mad[eyes] = mad_skin(p[skin]), mad_eyes(p[eyes])
    faces = [tuple(f.vertices) for f in mesh.polygons if skin[f.vertices[0]]]
    for eye in (eyes & (p[:, 0] > 0), eyes & (p[:, 0] < 0)):
        mad[eye] = in_front(mad[eye], mad, faces)
    blink[eyes] -= sh.eye_seat()[1] * BLINK_DEPTH
    for name, points in (("Mad", mad), ("Blink", blink)):
        key = keys.get(name) or obj.shape_key_add(name=name, from_mix=False)
        key.data.foreach_set("co", points.astype(np.float32).ravel())
        key.value = 0
    mesh.update()
    print(obj.name, "%d points of skin, %d of eyes" % (skin.sum(), eyes.sum()), flush=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    bpy.context.preferences.filepaths.save_version = 0
    for obj in sorted((o for o in bpy.data.objects if o.name.startswith("BigFoot_LOD")), key=lambda o: o.name):
        add_expressions(obj)
    clean_skin_under_eyes(bpy.data.objects["BigFoot_LOD0"])
    path = os.path.abspath(args[args.index("--out") + 1]) if "--out" in args else bpy.data.filepath
    bpy.ops.wm.save_as_mainfile(filepath=path)


if __name__ == "__main__":
    main()
