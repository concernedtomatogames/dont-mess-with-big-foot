"""Builds Yogurt, Bigfoot's dog: five levels of detail, one material and its textures, saved as a .blend. No skeleton yet.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Dog/build_dog.py -- [--out FOLDER] [--size PIXELS] [--cache FOLDER] [--replace]

The .blend is the original once somebody edits it, so an existing dog is only overwritten with --replace.

How the dog is made: a smooth clay surface from dog_shape.py, turned into even quads, with a cut for the mouth and a pocket
behind it, so it can bark. Nose, eyes, tongue, collar, name tag and the hairs that stand out are islands of the same mesh.
The colors and the relief are calculated for every pixel of the texture from its place on the dog, so they have no seams. The levels of detail share the texture: only the shape gets simpler, and then
every corner looks up its paint and its shading on the best level.
"""
import hashlib
import math
import os
import sys
import time
from concurrent.futures import ThreadPoolExecutor

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import dog_shape as ds  # noqa: E402
import dog_paint as paint  # noqa: E402
from dog_shape import normalize, project, smoothstep, v  # noqa: E402
from shapes import extract  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default


OUT = os.path.abspath(option("--out", os.path.join(HERE, "..", "..", "Assets", "Meshes", "Characters")))
SIZE = int(option("--size", 2048))
CACHE = option("--cache", None)     # a folder that keeps the slow remeshing between two builds of the same shape
QUADS = 2450    # enough for twelve around a leg, so it bends well; ears and muzzle get four times as many
START = time.time()

BODY, BAG, TONGUE, NOSE, LOCKS, EYE, TAG, ROPE, PLAIN = range(9)


def log(*words):
    print("%4.0fs" % (time.time() - START), *words, flush=True)


# ---------------------------------------------------------------- blender helpers

def activate(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[-1]


def new_object(name, points, faces, part=0, uv=None):
    """part: one number, or one per face. uv: one per corner of the faces."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(np.asarray(points, dtype=float).tolist(), [], [tuple(int(i) for i in f) for f in faces])
    count = len(mesh.polygons)
    mesh.polygons.foreach_set("use_smooth", np.ones(count, dtype=bool))
    mesh.attributes.new("part", "INT", "FACE").data.foreach_set("value", np.broadcast_to(part, count).astype(np.int32))
    layer = mesh.uv_layers.new(name="UVMap")
    if uv is not None:
        layer.data.foreach_set("uv", np.asarray(uv, dtype=np.float32).ravel())
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def joined(objects, name):
    activate(*objects)
    if len(objects) > 1:
        bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = obj.data.name = name
    return obj


def read(collection, name, width, kind=np.float32):
    a = np.empty(len(collection) * width, dtype=kind)
    collection.foreach_get(name, a)
    return a.reshape(-1, width) if width > 1 else a


def coordinates(obj):
    return read(obj.data.vertices, "co", 3).astype(float)


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def quad_mesh(name, field, low, high, voxel, count, part):
    """An even mesh of about `count` quads that lies on the surface."""
    kept = None
    if CACHE:
        with open(ds.__file__, "rb") as shape:
            kept = os.path.join(CACHE, "%s-%s.npz" % (name, hashlib.md5(shape.read() + repr((voxel, count)).encode()).hexdigest()))
        if os.path.exists(kept):
            a = np.load(kept)
            return new_object(name, a["points"], a["faces"], part)
    # Reads the field in slices, several at a time.
    low, high = v(*low), v(*high)
    with ThreadPoolExecutor(max(1, os.cpu_count() // 2)) as pool:
        points, faces = extract(lambda p: np.concatenate(list(pool.map(field, np.array_split(p, 4)))) if len(p) > 8000 else field(p), low, high, voxel)
    obj = new_object(name, points, faces, part)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for _ in range(2):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    loose = sum(not e.is_manifold for e in bm.edges)
    bm.to_mesh(obj.data)
    bm.free()
    if loose:
        raise ValueError("%s has %d open edges" % (name, loose))
    activate(obj)
    bpy.ops.object.quadriflow_remesh(mode="FACES", target_faces=count, use_preserve_sharp=False,
                                     use_preserve_boundary=False, use_mesh_symmetry=False, seed=3)
    if len(obj.data.polygons) > count * 1.5:
        raise ValueError(name + " was not remeshed")
    points = project(field, coordinates(obj), 5)
    faces = [tuple(p.vertices) for p in obj.data.polygons]
    bpy.data.objects.remove(obj)
    if kept and all(len(f) == 4 for f in faces):
        np.savez(kept, points=points, faces=np.array(faces))
    log(name, len(faces), "faces")
    return new_object(name, points, faces, part)


# ---------------------------------------------------------------- mouth

def open_mouth(obj):
    """Cuts the muzzle from one corner of the mouth to the other and puts a pocket behind the cut. The lips touch, so the
    cut can't be seen until the jaw goes down."""
    corner, tip = ds.MOUTH_CORNER, ds.MOUTH_TIP
    along = normalize(tip - corner)
    up = np.cross(v(1, 0, 0), along)
    up *= np.sign(up[2])
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    part = bm.faces.layers.int["part"]
    near = [f for f in bm.faces if f.calc_center_median().y < corner[1] and abs(f.calc_center_median().z - corner[2]) < 0.03]
    geom = list({x for f in near for x in (*f.verts, *f.edges)}) + near
    cut = bmesh.ops.bisect_plane(bm, geom=geom, dist=0.0008, plane_co=corner, plane_no=up)["geom_cut"]
    edges = [e for e in cut if isinstance(e, bmesh.types.BMEdge)]
    bmesh.ops.split_edges(bm, edges=edges)
    border = [e for e in bm.edges if e.is_boundary]
    # Walk around the opening once.
    loop, edge = [border[0].verts[0]], border[0]
    while True:
        after = edge.other_vert(loop[-1])
        if after is loop[0]:
            break
        loop.append(after)
        edge = next(e for e in after.link_edges if e.is_boundary and e is not edge)
    if len(loop) != len(border):
        raise ValueError("the mouth is not a single opening")
    lips = np.array([p.co[:] for p in loop])
    level = np.array([np.mean([(v(*f.calc_center_median()) - corner) @ up for f in p.link_faces]) for p in loop])
    middle = corner + along * 0.018
    corners = smoothstep(0.0, 0.016, (lips - corner) @ along)
    rise = np.sign(level) * corners
    rings = [loop]
    for inward, height in ((0.06, 0.0012), (0.17, 0.0075), (0.42, 0.0120), (0.75, 0.0080)):
        ring = lips + (middle - lips) * inward + (rise * height)[:, None] * up
        rings.append([bm.verts.new(p) for p in ring])
    count = len(loop)
    fresh = []
    for a, b in zip(rings, rings[1:]):
        for k in range(count):
            fresh.append(bm.faces.new((a[k], a[(k + 1) % count], b[(k + 1) % count], b[k])))
    end = bm.verts.new(middle)
    fresh += [bm.faces.new((rings[-1][k], rings[-1][(k + 1) % count], end)) for k in range(count)]
    for f in fresh:
        f[part], f.smooth = BAG, True
    bm.normal_update()
    # The new faces have to follow the direction of the skin they are attached to.
    if any(len(e.link_faces) == 2 and not e.is_contiguous for p in loop for e in p.link_edges):
        bmesh.ops.reverse_faces(bm, faces=fresh)
    for k in range(count):
        e = bm.edges.get((loop[k], loop[(k + 1) % count]))
        e.smooth = False
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    log("mouth:", count, "points around the opening")


def finer(obj, where, field):
    """Splits every quad of a place in four, so that its outline is round."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    inside = where(np.array([f.calc_center_median()[:] for f in bm.faces]))
    edges = list({e for f, chosen in zip(list(bm.faces), inside) if chosen for e in f.edges})
    bmesh.ops.subdivide_edges(bm, edges=edges, cuts=1, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    fresh = [p for p in bm.verts if where(np.array([p.co[:]]))[0]]
    # Spread the points evenly, or the thin rim of an ear gets folds.
    for step in range(6):
        middle = np.array([np.mean([e.other_vert(p).co[:] for e in p.link_edges], axis=0) for p in fresh])
        now = np.array([p.co[:] for p in fresh])
        for p, at in zip(fresh, project(field, now * 0.5 + middle * 0.5 if step < 5 else now, 3)):
            p.co = at
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def check_nothing_is_missing(obj, most=0.006):
    """QuadriFlow sometimes cuts off the tip of a thin part, depending on the number of quads."""
    points, _ = extract(ds.body, (-0.15, -0.36, -0.01), (0.18, 0.27, 0.57), 0.006)
    tree = BVHTree.FromPolygons(coordinates(obj).tolist(), [tuple(f.vertices) for f in obj.data.polygons])
    far = np.array([tree.find_nearest(Vector(p))[3] for p in points])
    log("the mesh is at most %.1f mm away from the shape" % (far.max() * 1000))
    if far.max() > most:
        raise ValueError("a part is missing near %s: try another number of QUADS" % np.round(points[far.argmax()], 3))


def tongue_mesh():
    rows, around = 4, 6
    points, faces = [], []
    for i in range(rows + 1):
        t = i / rows
        y = -0.247 - 0.050 * t
        wide = 0.0135 * math.sqrt(max(0.03, 1 - (2 * t - 1) ** 4)) * (1 - 0.12 * t)
        for k in range(around):
            a = 2 * math.pi * k / around
            points.append((wide * math.cos(a), y, 0.4318 + 0.0030 * math.sin(a) - 0.0012 * (abs(math.cos(a)) < 0.1) * (math.sin(a) > 0)))
    for i in range(rows):
        for k in range(around):
            m = (k + 1) % around
            faces.append((i * around + k, i * around + m, (i + 1) * around + m, (i + 1) * around + k))
    faces += [tuple(range(around))[::-1], tuple(rows * around + k for k in range(around))]
    faces = [f for f in faces if len(f) == 4] + [(f[0], f[i], f[i + 1]) for f in faces if len(f) > 4 for i in range(1, len(f) - 1)]
    return new_object("Tongue", points, faces, TONGUE)


# ---------------------------------------------------------------- texture space

def charts(obj):
    """Which piece of the texture every face belongs to, so that the seams go where nobody looks."""
    mesh = obj.data
    part = read(mesh.attributes["part"].data, "value", 1, np.int32)
    p = read(mesh.polygons, "center", 3).astype(float)
    n = read(mesh.polygons, "normal", 3).astype(float)
    side = (p[:, 0] > 0).astype(int)
    chart = 10 + side                                                     # body
    chart[(p - ds.COLLAR_AT) @ ds.COLLAR_AXIS > 0] += 2            # head: the seam is under the collar
    outer = (n[:, 0] * np.sign(p[:, 0]) > 0).astype(int)
    front = (p[:, 2] < 0.185) & (p[:, 1] < -0.02)
    hind = (p[:, 2] < 0.175) & (p[:, 1] > 0.02)
    chart[front] = (20 + side * 2 + outer)[front]
    chart[hind] = (30 + side * 2 + outer)[hind]
    d, along = ds.tail(p)
    on_tail = (d < 0.004) & (along > 0.16)
    chart[on_tail] = 40 + (n[on_tail, 0] > 0)
    for i, ear in enumerate((ds.RIGHT_EAR, ds.LEFT_EAR)):
        a, _, _ = ear.local(p)
        on = (ear(p) < 0.0035) & (a > 0.012)
        chart[on] = 50 + 2 * i + (n[on] @ ear.out > 0)
    chart[part != BODY] = 100 + part[part != BODY]
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    around = [[e2.index for e in f.edges for e2 in e.link_faces if e2 is not f] for f in bm.faces]
    # Straighten the borders and give loose crumbs to their neighbors.
    for _ in range(12):
        old = chart.copy()
        for i, others in enumerate(around):
            if part[i] == BODY and others:
                values, times = np.unique(old[[j for j in others if part[j] == BODY] or [i]], return_counts=True)
                if times.max() >= 3 and values[times.argmax()] != old[i]:
                    chart[i] = values[times.argmax()]
    for _ in range(6):
        seen, changed = np.zeros(len(chart), dtype=bool), 0
        for i in range(len(chart)):
            if seen[i] or part[i] != BODY:
                continue
            group, queue = [i], [i]
            seen[i] = True
            while queue:
                for j in around[queue.pop()]:
                    if not seen[j] and chart[j] == chart[i]:
                        seen[j] = True
                        group.append(j)
                        queue.append(j)
            if len(group) < 45:
                border = [chart[j] for g in group for j in around[g] if chart[j] != chart[i] and part[j] == BODY]
                if border:
                    values, times = np.unique(border, return_counts=True)
                    chart[group] = values[times.argmax()]
                    changed += 1
        if not changed:
            break
    for e in bm.edges:
        e.seam = bool(len(e.link_faces) != 2 or chart[e.link_faces[0].index] != chart[e.link_faces[1].index])
    bm.to_mesh(mesh)
    bm.free()


# Places of the texture that several islands share: width and height in meters, and how much bigger than life they are.
SHARED = {LOCKS: (0.080, 0.060, 1.0), EYE: (0.024, 0.024, 1.6), TAG: (0.044, 0.044, 2.2), ROPE: (0.070, 0.034, 1.0), PLAIN: (0.02, 0.02, 1.0)}


def lay_out(objects):
    """One texture for everything. Returns the mesh and, for each shared place, how to get from 0..1 to the texture."""
    sheets = []
    for i, (part, (w, h, zoom)) in enumerate(SHARED.items()):
        w, h = w * zoom, h * zoom
        sheets.append(new_object("Sheet", [(2 + i, 0, 0), (2 + i + w, 0, 0), (2 + i + w, h, 0), (2 + i, h, 0)], [(0, 1, 2, 3)], part))
    obj = joined(sheets + objects, "Dog")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    # Nobody sees much of the inside of the mouth.
    bpy.ops.object.mode_set(mode="OBJECT")
    part = read(obj.data.attributes["part"].data, "value", 1, np.int32)
    layer, small = obj.data.uv_layers["UVMap"].data, np.zeros(len(obj.data.loops), dtype=bool)
    for f in obj.data.polygons:
        small[f.loop_start:f.loop_start + f.loop_total] = part[f.index] == BAG
    uv = read(layer, "uv", 2)
    uv[small] *= 0.35
    layer.foreach_set("uv", uv.ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="ADD", margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")
    part = read(obj.data.attributes["part"].data, "value", 1, np.int32)
    uv = read(obj.data.uv_layers["UVMap"].data, "uv", 2)
    places = {}
    for f in obj.data.polygons:
        if part[f.index] in SHARED:
            order = {tuple(np.round(obj.data.vertices[obj.data.loops[i].vertex_index].co, 4)): uv[i] for i in f.loop_indices}
            corners = [order[k] for k in sorted(order, key=lambda c: (c[1], c[0]))]     # 00, 10, 01, 11
            places[int(part[f.index])] = np.array([corners[0], corners[1] - corners[0], corners[2] - corners[0]], dtype=float)
    return obj, places


def on_sheet(places, part, st):
    o, a, b = places[part]
    st = np.asarray(st)
    return o + st[..., :1] * a + st[..., 1:] * b


# ---------------------------------------------------------------- every pixel of the texture

def pixels_of(obj):
    """For every covered pixel: its index, part, place, normal, tangent and the sign of the third direction."""
    mesh = obj.data
    mesh.calc_loop_triangles()
    mesh.calc_tangents(uvmap="UVMap")
    corners = read(mesh.loop_triangles, "loops", 3, np.int32)
    owner = read(mesh.loop_triangles, "polygon_index", 1, np.int32)
    part = read(mesh.attributes["part"].data, "value", 1, np.int32)[owner]
    uv = read(mesh.uv_layers["UVMap"].data, "uv", 2).astype(float) * SIZE - 0.5
    where = coordinates(obj)[read(mesh.loops, "vertex_index", 1, np.int32)]
    normal, tangent = read(mesh.loops, "normal", 3).astype(float), read(mesh.loops, "tangent", 3).astype(float)
    sign = read(mesh.loops, "bitangent_sign", 1).astype(float)
    data = np.hstack([where, normal, tangent, sign[:, None], uv / SIZE])
    index, values, parts = [], [], []
    for t, (a, b, c) in enumerate(corners):
        pa, pb, pc = uv[a], uv[b], uv[c]
        low = np.maximum(np.floor(np.minimum(np.minimum(pa, pb), pc)).astype(int) - 1, 0)
        high = np.minimum(np.ceil(np.maximum(np.maximum(pa, pb), pc)).astype(int) + 2, SIZE)
        area = (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pb[1] - pa[1]) * (pc[0] - pa[0])
        if abs(area) < 1e-9:
            continue
        x, y = np.meshgrid(np.arange(low[0], high[0]), np.arange(low[1], high[1]))
        x, y = x.ravel(), y.ravel()
        wb = ((x - pa[0]) * (pc[1] - pa[1]) - (y - pa[1]) * (pc[0] - pa[0])) / area
        wc = ((pb[0] - pa[0]) * (y - pa[1]) - (pb[1] - pa[1]) * (x - pa[0])) / area
        inside = (wb >= -1e-6) & (wc >= -1e-6) & (wb + wc <= 1 + 1e-6)
        wb, wc = wb[inside, None], wc[inside, None]
        index.append(y[inside] * SIZE + x[inside])
        values.append(data[a] * (1 - wb - wc) + data[b] * wb + data[c] * wc)
        parts.append(np.full(inside.sum(), part[t], dtype=np.int32))
    index, values, parts = np.concatenate(index), np.vstack(values), np.concatenate(parts)
    flipped = sum((uv[b][0] - uv[a][0]) * (uv[c][1] - uv[a][1]) - (uv[b][1] - uv[a][1]) * (uv[c][0] - uv[a][0]) < 0 for a, b, c in corners)
    _, first, times = np.unique(index, return_index=True, return_counts=True)
    log("texture: %.0f%% used, %d pixels used twice, %d mirrored triangles" % (100 * len(first) / SIZE ** 2, (times > 2).sum(), flipped))
    mesh.free_tangents()
    return index[first], parts[first], values[first]


def spread(image, covered, steps=12):
    """Extends the islands into the empty pixels around them."""
    for _ in range(steps):
        total, weight = np.zeros_like(image), np.zeros(covered.shape, dtype=np.float32)
        for axis in (0, 1):
            for step in (-1, 1):
                w = np.roll(covered, step, axis)
                total += np.roll(image, step, axis) * w[..., None]
                weight += w
        grow = ~covered & (weight > 0)
        image[grow] = total[grow] / weight[grow][:, None]
        covered = covered | grow
    return image, covered


def shade(obj, size=512):
    """How much of the sky every place sees, baked by Cycles."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples, scene.cycles.use_denoising = 32, False
    scene.world = scene.world or bpy.data.worlds.new("World")
    scene.world.light_settings.distance = 0.10
    image = bpy.data.images.new("Shade", size, size, float_buffer=True, is_data=True)
    mat = bpy.data.materials.new("Shade")
    nodes = mat.node_tree.nodes
    node = nodes.new("ShaderNodeTexImage")
    node.image = image
    nodes.active = node
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    activate(obj)
    bpy.ops.object.bake(type="AO", margin=6, use_clear=True)
    a = np.empty(size * size * 4, dtype=np.float32)
    image.pixels.foreach_get(a)
    a = a.reshape(size, size, 4)[..., 0]
    for axis in (0, 1):
        a = a * 0.5 + (np.roll(a, 1, axis) + np.roll(a, -1, axis)) * 0.25
        a = np.repeat(a, SIZE // size, axis=axis)
    obj.data.materials.clear()
    bpy.data.images.remove(image)
    log("baked the shade")
    return a


def textures(obj):
    index, part, values = pixels_of(obj)
    where, normal, tangent, sign, uv = values[:, :3], normalize(values[:, 3:6]), values[:, 6:9], values[:, 9:10], values[:, 10:]
    color, smooth = np.zeros((len(index), 3)), np.full(len(index), 0.3)
    bumps = np.tile(v(0, 0, 1), (len(index), 1))
    for kind in np.unique(part):
        m = part == kind
        if kind in SHARED:
            o, a, b = PLACES[kind]
            q = uv[m] - o
            st = np.column_stack([q @ a / (a @ a), q @ b / (b @ b)])
            size = v(*SHARED[kind][:2])
            color[m], smooth[m], bumps[m] = paint.sheet(kind, st, size)
            # The height was drawn along the sheet, which may have been turned.
            along = np.vstack([a / np.linalg.norm(a), b / np.linalg.norm(b)])
            bumps[m, :2] = bumps[m, :2] @ along
            continue
        p, wanted = where[m], np.empty((m.sum(), 3))
        n, at = normal[m], np.nonzero(m)[0]

        def work(start):
            s = slice(start, start + 40000)
            color[at[s]], smooth[at[s]], wanted[s] = paint.surface(kind, p[s], n[s])

        with ThreadPoolExecutor(max(1, os.cpu_count() // 2)) as pool:
            list(pool.map(work, range(0, len(p), 40000)))
        t = normalize(tangent[m] - np.einsum("ij,ij->i", tangent[m], n)[:, None] * n)
        b = np.cross(n, t) * np.sign(sign[m])
        bumps[m] = np.column_stack([np.einsum("ij,ij->i", wanted, x) for x in (t, b, n)])
    log("painted")
    bumps[:, 2] = np.maximum(bumps[:, 2], 0.35)
    bumps = normalize(bumps)
    image, covered = np.zeros((SIZE * SIZE, 7), dtype=np.float32), np.zeros(SIZE * SIZE, dtype=bool)
    image[index] = np.column_stack([color, smooth, bumps * 0.5 + 0.5])
    covered[index] = True
    flat = np.zeros(SIZE * SIZE, dtype=bool)
    flat[index] = part >= LOCKS
    return image.reshape(SIZE, SIZE, 7), covered.reshape(SIZE, SIZE), flat.reshape(SIZE, SIZE)


def save_png(name, rgba, data):
    image = bpy.data.images.new(name, SIZE, SIZE, alpha=True, is_data=data)
    image.alpha_mode = "CHANNEL_PACKED"
    image.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(OUT, name + ".png")
    image.file_format = "PNG"
    image.save()
    return image


def game_material(image):
    color = image[..., :3]
    srgb = np.where(color <= 0.0031308, color * 12.92, 1.055 * np.maximum(color, 1e-8) ** (1 / 2.4) - 0.055)
    # The alpha channel holds smoothness, not transparency.
    base = save_png("dog_BaseColor", np.dstack([srgb, image[..., 3]]), False)
    relief = save_png("dog_Normal", np.dstack([image[..., 4:7], np.ones((SIZE, SIZE))]), True)
    mat = bpy.data.materials.new("Dog")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out, shader, colors, bump, convert, invert = (nodes.new("ShaderNode" + n) for n in (
        "OutputMaterial", "BsdfPrincipled", "TexImage", "TexImage", "NormalMap", "Math"))
    colors.image, bump.image = base, relief
    invert.operation = "SUBTRACT"
    invert.inputs[0].default_value = 1
    for node, place in ((shader, (0, 0)), (colors, (-700, 150)), (bump, (-700, -200)), (convert, (-300, -200)), (invert, (-300, 0)), (out, (300, 0))):
        node.location = place
    links.new(colors.outputs["Color"], shader.inputs["Base Color"])
    links.new(colors.outputs["Alpha"], invert.inputs[1])
    links.new(invert.outputs[0], shader.inputs["Roughness"])
    links.new(bump.outputs["Color"], convert.inputs["Color"])
    links.new(convert.outputs[0], shader.inputs["Normal"])
    links.new(shader.outputs[0], out.inputs["Surface"])
    mat.use_backface_culling = True
    return mat


# ---------------------------------------------------------------- islands with shared texture

# Where his left eye looks: between straight ahead and the direction of the skin.
EYE_OUT = normalize(v(0.58, -0.73, 0.34))

def eye_meshes(rings=3, segments=18, on=None):
    """Two slices of a ball, almost flush with the face, like Bigfoot's. on: a simpler skin that must not cover them."""
    objects = []
    for side in (1, -1):
        way = ds.EYE_WAY * v(side, 1, 1)
        seat = ds.march(ds.body, ds.EYE_FROM * v(side, 1, 1), way)
        out = v(side, 1, 1) * EYE_OUT
        across = normalize(np.cross(v(0, 0, 1), out))
        up = np.cross(out, across)
        dome = ds.EYE_RISE - ds.EYE_EDGE
        ball = (ds.EYE_RADIUS ** 2 + dome ** 2) / (2 * dome)
        flat, high, faces = [(0.0, 0.0)], [ds.EYE_RISE], []
        for n in range(1, rings + 1):
            r = min(1, n / max(1, rings - 1))
            for k in range(segments):
                a = 2 * math.pi * k / segments
                flat.append((r * math.cos(a), r * math.sin(a)))
                high.append(ds.EYE_RISE - ball + math.sqrt(ball ** 2 - (r * ds.EYE_RADIUS) ** 2) if n < rings or rings == 1 else -0.004)
        for k in range(segments):
            m = (k + 1) % segments
            faces.append((0, 1 + k, 1 + m))
            faces += [(1 + n * segments + k, 1 + (n + 1) * segments + k, 1 + (n + 1) * segments + m, 1 + n * segments + m) for n in range(rings - 1)]
        flat = np.array(flat)
        grow = np.ones(len(flat))
        grow[-segments:] = 1.12 if rings > 1 else 0.95     # the rim goes into the face, so its paint is the edge of the eye
        points = seat + (flat[:, :1] * across + flat[:, 1:] * up) * ds.EYE_RADIUS * (1 if rings > 1 else 1.25) + np.array(high)[:, None] * out
        if on:
            hidden = [on.ray_cast(Vector(q + out * 0.03), Vector(-out), 0.03)[3] for q in (points[:-segments] if rings > 1 else points)]
            points = points + out * max(0, *(0.0312 - d for d in hidden if d is not None), 0)
        st = 0.5 + 0.42 * flat * grow[:, None]
        uv = on_sheet(PLACES, EYE, st[[i for f in faces for i in f]])
        objects.append(new_object("Eye", points, faces, EYE, uv))
    return objects


def neck_circle(count, center=ds.COLLAR_AT, above=0.0035):
    """Points around the neck where the collar goes, and the direction away from the neck in each."""
    axis = ds.COLLAR_AXIS
    front = normalize(v(0, -1, 0) - (v(0, -1, 0) @ axis) * axis)
    left = np.cross(axis, front) * -1
    left *= np.sign(left[0])
    a = 2 * math.pi * np.arange(count)[:, None] / count
    ways = front * np.cos(a) + left * np.sin(a)
    points = ds.march(ds.body, center, ways) + ways * above
    for _ in range(3):
        points = points * 0.5 + (np.roll(points, 1, 0) + np.roll(points, -1, 0)) * 0.25
    return points, ways


def collar_mesh(count=32, around=5):
    """The rope. With two points around it is a flat band."""
    radius = 0.0052
    points, ways = neck_circle(44)
    # Fewer points of the same circle, further out so that the straight pieces between them don't cut into the neck.
    where = np.arange(count) * 44 / count
    low, part = where.astype(int), (where % 1)[:, None]
    points, ways = (a[low] * (1 - part) + a[(low + 1) % 44] * part for a in (points, ways))
    points = points + ways * 0.066 * (1 / math.cos(math.pi / count) - 1) * (count < 44)
    rings, uv, faces = [], [], []
    for k in range(count):
        for j in range(around):
            a = 2 * math.pi * j / around if around > 2 else 0
            high = math.sin(a) if around > 2 else j * 2 - 1
            rings.append(points[k] + radius * (ways[k] * math.cos(a) * (1 if around > 3 else 0.7) + ds.COLLAR_AXIS * high))
    for k in range(count):
        for j in range(around if around > 2 else 1):
            m, n = (k + 1) % count, (j + 1) % around
            face = [k * around + j, m * around + j, m * around + n, k * around + n]
            s0, t0, wide = (k * 44 / count % 11) / 11, j / around, min(4 / count, 1)
            s0 = min(s0, 1 - wide)
            corner = [(s0, t0), (s0 + wide, t0), (s0 + wide, t0 + 1 / around), (s0, t0 + 1 / around)]
            faces.append(face)
            uv += corner
    rings = np.array(rings)
    a, b, c = (rings[[f[i] for f in faces]] for i in range(3))
    out = np.cross(b - a, c - a)
    centers = np.repeat(points, around if around > 2 else 1, axis=0)
    if np.einsum("ij,ij->i", out, (a + c) / 2 - centers).sum() < 0:
        uv = np.array(uv).reshape(-1, 4, 2)[:, ::-1].reshape(-1, 2)
        faces = [f[::-1] for f in faces]
    return new_object("Collar", rings, faces, ROPE, on_sheet(PLACES, ROPE, np.array(uv))), points[0], ways[0]


def tag_mesh(top, way, segments=32, simple=False):
    """The lid of a yogurt, hanging by its tab from the collar."""
    radius, thick = 0.0205, 0.0026
    # It rests on the chest, a little tilted like everything that hangs.
    ring = top + way * 0.0045 - v(0, 0, 0.0055)
    middle = ring - v(0, 0, radius + 0.0025)
    skin = ds.march(ds.body, middle * v(1, 0, 1) + v(0, -0.12, 0), v(0, -1, 0), 0.16)
    low = ds.march(ds.body, (middle - v(0, 0, radius)) * v(1, 0, 1) + v(0, -0.12, 0), v(0, -1, 0), 0.16)
    middle[1] = min(skin[1], low[1] + 0.004) - 0.0055
    up = normalize(ring - middle)
    turn = math.radians(5)
    across = v(1, 0, 0) * math.cos(turn) + up * math.sin(turn)
    up = normalize(up - (up @ across) * across)
    out = np.cross(across, up)
    out *= np.sign(-out[1])
    outline = []
    for k in range(segments):
        a = 2 * math.pi * k / segments
        r = radius * (1 + 0.018 * math.cos(16 * a) * (segments == 32))
        tab = max(0, math.sin(a)) ** 40 * 0.0052 * (segments >= 16)
        outline.append((r * math.cos(a), r * math.sin(a) + tab))
    outline = np.array(outline)
    points, st = [], []
    for scale, height in ((0.90, thick), (1.0, thick * 0.72), (1.0, -0.0004)):
        for x, y in outline * scale:
            points.append(middle + across * x + up * y + out * height)
            st.append((0.5 + x / 0.044, 0.44 + y / 0.044))
    points.append(middle + out * thick * 0.8)
    st.append((0.5, 0.44))
    end = len(points) - 1
    # Seen from the front `across` goes to the right of the picture, so this order looks outwards.
    inner = 1 if simple else 0
    faces = [(end, inner * segments + k, inner * segments + (k + 1) % segments) for k in range(segments)]
    for n in range(2):
        faces += [(n * segments + k, (n + 1) * segments + k, (n + 1) * segments + (k + 1) % segments, n * segments + (k + 1) % segments)
                  for k in range(segments)]
    faces.append(tuple(2 * segments + k for k in range(segments))[::-1])
    faces = faces[:-1] + [(faces[-1][0], faces[-1][i], faces[-1][i + 1]) for i in range(1, segments - 1)]
    points, st = np.array(points), np.array(st)
    a, b, c = (points[list(faces[0])[i]] for i in range(3))
    if np.cross(b - a, c - a) @ out < 0:
        faces = [f[::-1] for f in faces]
    lid = new_object("Tag", points, faces, TAG, on_sheet(PLACES, TAG, st[[i for f in faces for i in f]]))
    if simple:      # only the front
        bpy.data.objects.remove(lid)
        lid = new_object("Tag", points, faces[:segments], TAG, on_sheet(PLACES, TAG, st[[i for f in faces[:segments] for i in f]]))
    if segments < 32:
        return [lid]
    # A small ring holds it.
    rings, faces, hold = [], [], middle + up * (radius + 0.0022) + out * thick * 0.4
    big, small, n, m = 0.0052, 0.0011, 10, 3
    for k in range(n):
        a = 2 * math.pi * k / n
        spoke = up * math.cos(a) + normalize(out + across * 0.35) * math.sin(a)
        for j in range(m):
            b = 2 * math.pi * j / m
            rings.append(hold + up * 0.0030 + spoke * (big + small * math.cos(b)) + np.cross(up, normalize(out + across * 0.35)) * small * math.sin(b))
    for k in range(n):
        for j in range(m):
            faces.append((k * m + j, ((k + 1) % n) * m + j, ((k + 1) % n) * m + (j + 1) % m, k * m + (j + 1) % m))
    rings = np.array(rings)
    a, b, c = (rings[faces[0][i]] for i in range(3))
    if np.cross(b - a, c - a) @ (a - hold - up * 0.0030 - normalize(rings[:m].mean(0) - hold - up * 0.0030) * big) < 0:
        faces = [f[::-1] for f in faces]
    return [lid, new_object("Ring", rings, faces, PLAIN, on_sheet(PLACES, PLAIN, np.full((len(faces) * 4, 2), 0.5)))]


# ---------------------------------------------------------------- the hairs that stand out

def lock(root, flow, length, width, thick, lift, cell, bend=0.0, rows=(0.0, 0.22, 0.48, 0.76)):
    """A pointed strand that follows the clay from its root and comes off towards its tip."""
    steps = 10
    p = project(ds.body, np.asarray(root, dtype=float)[None], 5)
    path, ups, way = [p[0]], [ds.gradient(ds.body, p)[0]], v(*flow)
    for _ in range(steps):
        way = normalize(way - (way @ ups[-1]) * ups[-1])
        p = project(ds.body, (path[-1] + way * length / steps)[None], 2)
        path.append(p[0])
        ups.append(ds.gradient(ds.body, p, 0.004)[0])
    path, ups = np.array(path), np.array(ups)
    points, st = [], []
    for t in (*rows, 1.0):
        i = min(int(t * steps), steps - 1)
        f = t * steps - i
        c, up = path[i] * (1 - f) + path[i + 1] * f, normalize(ups[i] * (1 - f) + ups[i + 1] * f)
        side = normalize(np.cross(path[i + 1] - path[i], up))
        c = c + up * (-0.0045 * (1 - t) ** 3 + lift * t ** 1.5) + side * bend * length * t * t
        if t == 1.0:
            points.append(c)
            st.append((0, 1))
            break
        w = width / 2 * (1 - 0.75 * t ** 2.2)
        for x, y in ((-1, 0), (0, 1), (1, 0)):
            points.append(c + side * w * x + up * thick * y * (1 - 0.45 * t))
            st.append((x, t))
    faces, n = [], len(rows)
    for r in range(n - 1):
        o = r * 3
        faces += [(o, o + 1, o + 4, o + 3), (o + 1, o + 2, o + 5, o + 4), (o + 2, o, o + 3, o + 5)]
    o, tip = (n - 1) * 3, n * 3
    faces += [(o, o + 1, tip), (o + 1, o + 2, tip), (o + 2, o, tip)]
    points = np.array(points)
    a, b, c = (points[faces[0][i]] for i in range(3))
    if np.cross(b - a, c - a) @ ups[0] < 0:
        faces = [f[::-1] for f in faces]
    st = np.array([((cell + 0.5 + 0.40 * x) / 8, 0.03 + 0.94 * t) for x, t in st])
    return points, faces, st[[i for f in faces for i in f]]


def hair(share=1.0, wider=1.0, rows=(0.0, 0.30, 0.66), chest=True, loose=True):
    """A few pointed strands where the photo has combed clay, and even fewer loose hairs where it has them.
    share: how many of the strands of the cheeks stay."""
    made, rng, budget = [], np.random.default_rng(5), 0.0
    side = lambda px, x: ds.side_point(px, x)
    for s in (-1, 1):
        # Cheeks: from under the ear down to the neck. Pixels of the root, length, width, lift, cell.
        for row, (y, count, length, lift) in enumerate(((212, 6, 0.056, 0.0040), (234, 6, 0.050, 0.0060), (256, 4, 0.036, 0.0065))):
            for k in range(count):
                x = 1048 + (k + 0.5 * (row % 2) + rng.uniform(-0.25, 0.25)) * 68 / count
                root = side((x, y + rng.uniform(-6, 6)), -0.055)
                root[0] = abs(root[0]) * s
                one = (root, (0.10 * s, 0.12 + rng.uniform(-0.13, 0.13), -1), length * rng.uniform(0.75, 1.15), rng.uniform(0.0085, 0.0125) * wider,
                       0.0036, lift * rng.uniform(0.6, 1.5), rng.integers(0, 4), rng.uniform(-0.09, 0.09), rows)
                budget += share
                if budget >= 1 - 1e-6:
                    budget -= 1
                    made.append(lock(*one))
    # Chest: pixels of the photo from the front.
    for x, y, length, lift, lean in ((303, 372, 0.028, 0.0060, -0.1), (334, 368, 0.028, 0.0055, 0.1), (318, 388, 0.032, 0.0080, 0.0), (346, 396, 0.027, 0.0060, 0.15),
                                     (292, 402, 0.026, 0.0060, -0.15), (332, 414, 0.028, 0.0085, 0.05), (308, 418, 0.030, 0.0085, -0.05), (350, 424, 0.022, 0.0060, 0.1)) if chest else ():
        root = front_point((x, y))
        made.append(lock(root, (lean, 0, -1), length * 1.1, 0.0070, 0.0030, lift, 4 + rng.integers(0, 3), rng.uniform(-0.12, 0.12), rows))
    # Loose hairs: thin, curved and far from each other.
    for root, flow, length, lift, bend in (
            (front_point((384, 322)), (0.5, 0, 0.6), 0.036, 0.020, 0.20), (front_point((396, 372)), (0.5, 0, -0.7), 0.034, 0.018, -0.2),
            (side((703, 392), -0.045), (0, 0.4, 0.9), 0.030, 0.016, 0.25), (side((965, 474), -0.030), (-0.2, 0.3, -0.6), 0.024, 0.014, 0.2),
            (side((838, 262), -0.030), (0, -0.4, 0.8), 0.026, 0.015, -0.25), (side((1112, 138), -0.012), (-0.1, 0.8, 0.3), 0.024, 0.014, 0.3)) if loose else ():
        made.append(lock(root, flow, length, 0.0015, 0.0010, lift, 7, bend, rows=(0.0, 0.40, 0.75)))
    points, faces, uv, base = [], [], [], 0
    for p, f, st in made:
        points.append(p)
        faces += [tuple(i + base for i in one) for one in f]
        uv.append(st)
        base += len(p)
    return new_object("Hair", np.vstack(points), faces, LOCKS, on_sheet(PLACES, LOCKS, np.vstack(uv)))


def front_point(px):
    """The point of the chest that the photo shows in a pixel."""
    _, _, distance, cx, cy, scale = ds.FRONT
    away, right, up = ds.camera_axes(ds.FRONT)
    eye = ds.TARGET + away * distance
    way = normalize(-away * distance + right * (px[0] - cx) / scale - up * (px[1] - cy) / scale)
    t = distance - 0.5
    for _ in range(90):
        d = ds.body((eye + way * t)[None])[0]
        t += d * 0.8
        if abs(d) < 1e-5:
            break
    return eye + way * t


# ---------------------------------------------------------------- levels of detail

# Triangles of the skin and of the nose, if the mouth can open, and the rest: rings and segments of the eyes, points along
# and around the collar, segments of the tag and if only its front stays, and the hair.
LEVELS = [
    dict(skin=2600, nose=80, mouth=True, eyes=(2, 12), collar=(24, 4), tag=(16, False),
         hair=dict(share=0.62, wider=1.35, rows=(0.0, 0.45), loose=False)),
    dict(skin=980, nose=36, mouth=False, eyes=(2, 8), collar=(16, 3), tag=(10, False),
         hair=dict(share=0.32, wider=1.9, rows=(0.0,), chest=False, loose=False)),
    dict(skin=310, nose=12, mouth=False, eyes=(1, 6), collar=(12, 2), tag=(6, True), hair=None),
    dict(skin=112, nose=None, mouth=False, eyes=(1, 4), collar=(8, 2), tag=(4, True), hair=None),
]


def pieces_of(obj, keep, name):
    """A copy with only some of the parts."""
    c = obj.copy()
    c.data = obj.data.copy()
    c.name = name
    bpy.context.scene.collection.objects.link(c)
    bm = bmesh.new()
    bm.from_mesh(c.data)
    part = bm.faces.layers.int["part"]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[part] not in keep], context="FACES")
    if BAG not in keep:     # the lips touch: without the pocket the cut can close
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(c.data)
    bm.free()
    return c


def simpler(obj, count, held=None):
    """Fewer triangles for the same shape. held: points that have to stay."""
    if held is not None:
        group = obj.vertex_groups.new(name="Free")
        group.add([int(i) for i in np.nonzero(~held)[0]], 1.0, "REPLACE")
    m = obj.modifiers.new("Decimate", "DECIMATE")
    m.ratio = min(1, count / triangles(obj))
    m.use_collapse_triangulate = True
    if held is not None:
        m.vertex_group = "Free"
    activate(obj)
    bpy.ops.object.modifier_apply(modifier=m.name)
    obj.vertex_groups.clear()
    obj.data.polygons.foreach_set("use_smooth", np.ones(len(obj.data.polygons), dtype=bool))
    return obj


class Paint:
    """Finds the texture and the shading of the best level at any place."""

    def __init__(self, obj):
        mesh = obj.data
        mesh.calc_loop_triangles()
        self.loops = read(mesh.loop_triangles, "loops", 3, np.int32)
        owner = read(mesh.loop_triangles, "polygon_index", 1, np.int32)
        part = read(mesh.attributes["part"].data, "value", 1, np.int32)[owner]
        self.uv = read(mesh.uv_layers["UVMap"].data, "uv", 2).astype(float)
        self.normal = read(mesh.corner_normals, "vector", 3).astype(float)
        self.point = coordinates(obj)[read(mesh.loops, "vertex_index", 1, np.int32)]
        # Pieces of the texture: triangles that share a corner of it.
        keys = {}
        parent = list(range(len(self.loops)))

        def top(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]
                i = parent[i]
            return i

        for t, corners in enumerate(self.loops):
            for c in corners:
                key = (*np.round(self.uv[c], 6), *np.round(self.point[c], 6))
                parent[top(t)] = top(keys.setdefault(key, t))
        self.chart = np.array([top(t) for t in range(len(self.loops))])
        self.part = part
        self.trees = {}
        self.all = {k: self.tree(np.nonzero(part == k)[0]) for k in np.unique(part)}

    def tree(self, chosen):
        corners = self.loops[chosen]
        return BVHTree.FromPolygons(self.point[corners].reshape(-1, 3).tolist(), np.arange(len(corners) * 3).reshape(-1, 3).tolist()), chosen

    def at(self, place, tree):
        """Texture place and normal on the closest triangle of a tree."""
        near, _, i, _ = tree[0].find_nearest(Vector(place))
        t = tree[1][i]
        a, b, c = self.point[self.loops[t]]
        w = np.linalg.lstsq(np.column_stack([b - a, c - a]), np.array(near) - a, rcond=None)[0]
        w = np.clip(np.array([1 - w.sum(), *w]), 0, 1)
        w /= w.sum()
        return w @ self.uv[self.loops[t]], w @ self.normal[self.loops[t]], t

    def onto(self, obj):
        """Paints a simpler skin. Each of its triangles stays inside one piece of the texture."""
        mesh = obj.data
        part = read(mesh.attributes["part"].data, "value", 1, np.int32)
        p, layer = coordinates(obj), mesh.uv_layers["UVMap"].data
        for f in mesh.polygons:
            corners = p[list(f.vertices)]
            inside = corners.mean(0) * 0.4 + corners * 0.6
            votes = [self.chart[self.at(q, self.all[part[f.index]])[2]] for q in (corners.mean(0), corners.mean(0), *inside)]
            chart = max(set(votes), key=votes.count)
            if chart not in self.trees:
                self.trees[chart] = self.tree(np.nonzero(self.chart == chart)[0])
            for i, q in zip(f.loop_indices, corners):
                layer[i].uv = self.at(q, self.trees[chart])[0]

    def shade(self, obj):
        """The normals of the best level, so a few triangles still look round."""
        mesh = obj.data
        part = read(mesh.attributes["part"].data, "value", 1, np.int32)
        normals, p = read(mesh.corner_normals, "vector", 3).astype(float), coordinates(obj)
        for f in mesh.polygons:
            if part[f.index] in (BODY, NOSE):
                for i, k in zip(f.loop_indices, f.vertices):
                    n = self.at(p[k], self.all[part[f.index]])[1]
                    normals[i] = normalize(n if n @ np.array(f.normal) > -0.2 else np.array(f.normal))
        mesh.normals_split_custom_set(normals.tolist())


def make_level(n, whole, paint_of, top, way):
    """whole: skin, mouth, tongue and nose of the best level."""
    plan = LEVELS[n - 1]
    skin = pieces_of(whole, (BODY, BAG) if plan["mouth"] else (BODY,), "Skin")
    held = None
    if plan["mouth"]:
        held = np.zeros(len(skin.data.vertices), dtype=bool)
        part = read(skin.data.attributes["part"].data, "value", 1, np.int32)
        touched = [set(), set()]
        for f in skin.data.polygons:
            touched[int(part[f.index] == BAG)].update(f.vertices)
        held[list(touched[0] & touched[1])] = True
    simpler(skin, plan["skin"], held)
    if plan["nose"]:
        nose = simpler(pieces_of(whole, (NOSE,), "Nose"), plan["nose"])
    else:
        around = [(-0.016, 0.004), (0, -0.013), (0.016, 0.004), (0, 0.012)]
        nose = new_object("Nose", [ds.NOSE_AT - v(0, 0.013, 0)] + [ds.NOSE_AT + v(x, 0.003, z) for x, z in around],
                          [(0, k + 1, (k + 1) % 4 + 1) for k in range(4)], NOSE)
    # The texture changes pieces under the collar, so no triangle may reach across it.
    bm = bmesh.new()
    bm.from_mesh(skin.data)
    bmesh.ops.bisect_plane(bm, geom=[*bm.verts, *bm.edges, *bm.faces], dist=0.002, plane_co=ds.COLLAR_AT, plane_no=ds.COLLAR_AXIS)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(skin.data)
    bm.free()
    for one in (skin, nose):
        paint_of.onto(one)
    parts = [nose, collar_mesh(*plan["collar"])[0], *tag_mesh(top, way, *plan["tag"])]
    cover = BVHTree.FromPolygons(coordinates(skin).tolist(), [tuple(f.vertices) for f in skin.data.polygons])
    parts += eye_meshes(*plan["eyes"], on=cover)
    if plan["mouth"]:
        parts.append(simpler(pieces_of(whole, (TONGUE,), "Tongue"), 40))
        paint_of.onto(parts[-1])
    if plan["hair"]:
        parts.append(hair(**plan["hair"]))
    obj = joined(parts + [skin], "Dog_LOD%d" % n)
    paint_of.shade(obj)
    log(obj.name, triangles(obj), "triangles,", len(obj.data.vertices), "points")
    return obj


# ---------------------------------------------------------------- all together

def without_sheets(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    part = bm.faces.layers.int["part"]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[part] in SHARED], context="FACES")
    bm.to_mesh(obj.data)
    bm.free()


def main():
    global PLACES
    target = os.path.join(OUT, "dog.blend")
    if os.path.exists(target) and "--replace" not in ARGS:
        raise SystemExit(target + " already exists. Add --replace to lose what is in it.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Few polygons can't follow the thin rims of the ears, so the ears start as fat lumps.
    skin = quad_mesh("Skin", lambda p: ds.body(p, -1), (-0.15, -0.36, -0.01), (0.18, 0.27, 0.57), 0.0032, QUADS, BODY)
    nose = quad_mesh("Nose", ds.nose, (-0.022, -0.334, 0.455), (0.022, -0.295, 0.489), 0.0011, 110, NOSE)
    finer(skin, lambda p: ((ds.ears(p, -1) < 0.004) & (np.abs(p[:, 0]) > 0.046) & (p[:, 2] > 0.45)) | (p[:, 1] < -0.272), lambda p: ds.body(p, -1))
    # Now flatten them and press the hollows into them, little by little.
    points = coordinates(skin)
    for hollow in np.linspace(-0.95, 1, 40):
        points = project(lambda p: ds.body(p, hollow), points, 2)
    skin.data.vertices.foreach_set("co", points.ravel())
    check_nothing_is_missing(skin)
    open_mouth(skin)
    charts(skin)
    # The back of the nose is inside the head.
    bm = bmesh.new()
    bm.from_mesh(nose.data)
    inside = ds.body(np.array([f.calc_center_median()[:] for f in bm.faces])) < -0.0035
    bmesh.ops.delete(bm, geom=[f for f, hidden in zip(list(bm.faces), inside) if hidden], context="FACES")
    bm.to_mesh(nose.data)
    bm.free()
    tongue = tongue_mesh()
    bm = bmesh.new()
    bm.from_mesh(tongue.data)
    for e in bm.edges:
        e.seam = len(e.link_faces) != 2 or (e.link_faces[0].normal.z > 0) != (e.link_faces[1].normal.z > 0)
    bm.to_mesh(tongue.data)
    bm.free()
    skin, PLACES = lay_out([tongue, nose, skin])
    log("laid out")
    image, covered, flat = textures(skin)
    without_sheets(skin)
    collar, top, way = collar_mesh()
    whole = pieces_of(skin, (BODY, BAG, TONGUE, NOSE), "Whole")
    whole.hide_render = True    # or it would shade the dog from the inside
    dog = joined([*eye_meshes(), collar, *tag_mesh(top, way), hair(), skin], "Dog_LOD0")
    ao = shade(dog)
    ao = np.where(flat, 1, np.clip(ao * 1.10, 0, 1))[..., None]
    # Some of the shade goes into the color, so it survives on Low quality without SSAO.
    image[..., :3] *= v(0.42, 0.34, 0.28) + v(0.58, 0.66, 0.72) * ao
    image, covered = spread(image, covered)
    image[~covered] = (*paint.CLAY, 0.3, 0.5, 0.5, 1)
    material = game_material(image)
    paint_of = Paint(whole)
    levels = [dog] + [make_level(n, whole, paint_of, top, way) for n in range(1, len(LEVELS) + 1)]
    bpy.data.objects.remove(whole)
    for n, one in enumerate(levels):
        points = coordinates(one)
        points[:, 2] -= ds.tip_drop(points)
        one.data.vertices.foreach_set("co", points.ravel())
        one.data.materials.clear()
        one.data.materials.append(dog.data.materials[0] if n else material)
        one.data.update()
        # The file opens with only the best level in view.
        one.hide_set(n > 0)
        one.hide_render = n > 0
    log(triangles(dog), "triangles,", len(dog.data.vertices), "points, size", np.round(coordinates(dog).max(0) - coordinates(dog).min(0), 3))
    for other in [o for o in bpy.data.objects if o not in levels]:
        bpy.data.objects.remove(other)
    for image in dog.data.materials[0].node_tree.nodes:
        if image.type == "TEX_IMAGE":
            image.image.filepath = "//" + os.path.basename(image.image.filepath_raw)
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=target, compress=True)
    log("saved", target)


if __name__ == "__main__":
    main()
