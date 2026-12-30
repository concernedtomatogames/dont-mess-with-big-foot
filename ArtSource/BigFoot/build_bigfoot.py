"""Builds Bigfoot: fur, face, textures, skeleton and four levels of detail, saved as a .blend.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/BigFoot/build_bigfoot.py -- [--out FOLDER] [--size PIXELS] [--replace]

The .blend is the original once somebody edits it, so an existing one is only overwritten with --replace.
After a build, run Tools > Big Foot > Rebuild Character in Unity.

How he is made: one smooth surface for all the fur, with dense small locks baked into its texture, and bigger pointed locks
of real geometry on top. Face, ears, hands and feet are islands of their own whose edges hide under the fur. Every level
of detail uses the same texture.
"""
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import expressions  # noqa: E402
import shapes as sh  # noqa: E402
from shapes import gradient, linear, noise, normalize, project, smoothstep, v  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default


OUT = os.path.abspath(option("--out", os.path.join(HERE, "..", "..", "Assets", "Meshes", "Characters", "BigFoot")))
SIZE = int(option("--size", 2048))
LIMIT = 20000
rng = np.random.default_rng(11)
START = time.time()

SKIN, BLUSH, LIP = "DDA173", "C8744A", "B06A4C"
EYE, MOUTH = "2B1711", "2A0D09"
# From the darkest fur, on his head, to the lightest, on his belly.
FUR = ["6B3416", "7A3F19", "874A1D", "965523", "A8632A", "B97236"]


def log(*words):
    print("%4.0fs" % (time.time() - START), *words, flush=True)


# ---------------------------------------------------------------- blender helpers

def activate(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[-1]


def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def new_object(name, points, faces, color=None, uv=None):
    """color: linear, one per point. uv: one per point."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(np.asarray(points).tolist(), [], [tuple(int(i) for i in f) for f in faces])
    mesh.polygons.foreach_set("use_smooth", np.ones(len(mesh.polygons), dtype=bool))
    if color is not None:
        layer = mesh.color_attributes.new("Paint", "FLOAT_COLOR", "POINT")
        layer.data.foreach_set("color", np.column_stack([np.clip(color, 0, 1), np.ones(len(points))]).astype(np.float32).ravel())
    if uv is not None:
        corner = np.empty(len(mesh.loops), dtype=int)
        mesh.loops.foreach_get("vertex_index", corner)
        mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", np.asarray(uv)[corner].astype(np.float32).ravel())
    mesh.update()
    return link(bpy.data.objects.new(name, mesh))


def copy_of(obj, name):
    c = obj.copy()
    c.data = obj.data.copy()
    c.name = name
    return link(c)


def joined(objects, name):
    activate(*objects)
    if len(objects) > 1:
        bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = obj.data.name = name
    return obj


def coordinates(obj):
    a = np.empty(len(obj.data.vertices) * 3)
    obj.data.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def set_coordinates(obj, points):
    obj.data.vertices.foreach_set("co", points.ravel())
    obj.data.update()


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def without_faces(obj, hidden):
    """Deletes the faces whose points are all hidden. hidden: one bool per point."""
    faces = [p.index for p in obj.data.polygons if all(hidden[i] for i in p.vertices)]
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in faces], context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def is_closed(points, faces):
    """True if every edge has two faces and the faces around every point form a single fan."""
    mesh = bpy.data.meshes.new("Test")
    mesh.from_pydata(points.tolist(), [], faces.tolist())
    bm = bmesh.new()
    bm.from_mesh(mesh)
    closed = all(p.is_manifold for p in bm.verts) and all(e.is_manifold for e in bm.edges)
    bm.free()
    bpy.data.meshes.remove(mesh)
    return closed


def quad_mesh(name, field, low, high, voxel, count):
    """An even mesh of about `count` quads that lies on the surface."""
    # Where two fingers almost touch, some grid sizes give a surface that touches itself.
    for size in voxel * np.array([1, 0.93, 0.87, 0.80, 0.74, 0.68, 0.62]):
        points, faces = sh.extract(field, low, high, size)
        if is_closed(points, faces):
            break
    else:
        raise ValueError(name + " has no closed surface")
    obj = new_object(name, points, faces)
    # QuadriFlow refuses edges without length. Smoothing opens them up, and the quads get snapped to the surface later.
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for _ in range(2):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(obj.data)
    bm.free()
    activate(obj)
    bpy.ops.object.quadriflow_remesh(mode="FACES", target_faces=count, use_preserve_sharp=False,
                                     use_preserve_boundary=False, use_mesh_symmetry=False, seed=3)
    if len(obj.data.polygons) > count * 1.5:
        raise ValueError(name + " was not remeshed")
    set_coordinates(obj, project(field, coordinates(obj), 4))
    obj.data.polygons.foreach_set("use_smooth", np.ones(len(obj.data.polygons), dtype=bool))
    log(name, len(obj.data.polygons), "faces")
    return obj


# ---------------------------------------------------------------- face

CENTER = v(0, -0.20, 2.44)
SPOKES, RINGS = 56, 17


def from_center(directions):
    """The point of the face in each direction, seen from the middle of the head."""
    far = np.full(len(directions), 0.9)
    for _ in range(90):
        far -= sh.face_plain(CENTER + directions * far[:, None]) * 0.7
    return CENTER + directions * far[:, None]


def face_mesh():
    """Loops of quads around the mouth, as an animator would draw them. Returns the skin and the inside of the mouth."""
    a = 2 * math.pi * np.arange(SPOKES) / SPOKES
    t = np.cos(a)
    upper, lower = sh.mouth(t)
    z = np.where(np.sin(a) >= 0, upper, lower)
    lip = np.column_stack([t * sh.MOUTH_HALF, np.full(SPOKES, -0.9), z])
    for _ in range(90):
        lip[:, 1] += sh.face_plain(lip) * 0.7
    first = normalize(lip - CENTER)
    back = math.radians(108)
    last = np.column_stack([np.cos(a) * math.sin(back), np.full(SPOKES, -math.cos(back)), np.sin(a) * math.sin(back)])
    angle = np.arccos(np.clip(np.einsum("ij,ij->i", first, last), -1, 1))[:, None]
    rings = [lip]
    for n in range(1, RINGS + 1):
        s = (n / RINGS) ** 1.18
        rings.append(from_center((first * np.sin((1 - s) * angle) + last * np.sin(s * angle)) / np.sin(angle)))
    points = np.vstack(rings)
    # Seen from the front the spokes turn counterclockwise, and the camera is on the -Y side.
    faces = [(n * SPOKES + k, n * SPOKES + (k + 1) % SPOKES, (n + 1) * SPOKES + (k + 1) % SPOKES, (n + 1) * SPOKES + k)[::-1]
             for n in range(RINGS) for k in range(SPOKES)]
    skin = new_object("Face", points, faces)

    inward = -gradient(sh.face_plain, lip)
    middle = (upper + lower) / 2
    open_way = np.column_stack([np.zeros(SPOKES), np.zeros(SPOKES), np.sign(z - middle) * (1 - np.abs(t) ** 6)])
    bag = [lip, lip + inward * 0.012 - open_way * 0.003, lip + inward * 0.040 + open_way * 0.006,
           lip * (0.93, 1, 1) + inward * 0.105 + open_way * 0.004]
    points = np.vstack(bag)
    faces = [(n * SPOKES + k, (n + 1) * SPOKES + k, (n + 1) * SPOKES + (k + 1) % SPOKES, n * SPOKES + (k + 1) % SPOKES)[::-1]
             for n in range(3) for k in range(SPOKES)]
    end = 3 * SPOKES
    half = SPOKES // 2
    faces.append((end, end + 1, end + SPOKES - 1))
    faces += [(end + k, end + k + 1, end + SPOKES - k - 1, end + SPOKES - k) for k in range(1, half - 1)]
    faces.append((end + half - 1, end + half, end + half + 1))
    depth = np.repeat([0.0, 0.55, 1.0, 1.0], SPOKES)[:, None]
    color = linear(LIP) * 0.75 * (1 - depth) + linear(MOUTH) * depth
    inside = new_object("Mouth", points, faces, color)
    return skin, inside


def eye_mesh(rings, segments):
    """An eye: a round slice of a ball that is almost completely inside the face, with a rim that goes further in.
    Returns where each point is on the visible disc, whose radius is 1, the points and the faces."""
    seat, out = sh.eye_seat()
    side = normalize(np.cross(v(0, 0, 1), out))
    up = np.cross(out, side)
    dome = sh.EYE_RISE - sh.EYE_EDGE
    ball = (sh.EYE_RADIUS ** 2 + dome ** 2) / (2 * dome)
    places, heights, faces = [(0.0, 0.0)], [sh.EYE_RISE], []
    for n in range(1, rings + 1):
        r = min(1, n / (rings - 1))
        height = sh.EYE_RISE - ball + math.sqrt(ball ** 2 - (r * sh.EYE_RADIUS) ** 2)
        for k in range(segments):
            a = 2 * math.pi * k / segments
            places.append((r * math.cos(a), r * math.sin(a)))
            heights.append(height if n < rings else -0.020)
    for k in range(segments):
        m = (k + 1) % segments
        faces.append((0, 1 + k, 1 + m))
        faces += [(1 + n * segments + k, 1 + (n + 1) * segments + k, 1 + (n + 1) * segments + m, 1 + n * segments + m)
                  for n in range(rings - 1)]
    places = np.array(places)
    flat = places * sh.EYE_RADIUS
    return places, seat + flat[:, :1] * side + flat[:, 1:] * up + np.array(heights)[:, None] * out, faces


# ---------------------------------------------------------------- strands: the texture that every lock shares

# The locks use the top and the right edge of the texture, 36 cells of 1/20 x 1/5. Everything else gets the other 80%.
CELLS = [(i * 0.05, 0.8) for i in range(20)] + [(0.8 + 0.05 * i, 0.2 * j) for j in range(4) for i in range(4)]
CELL = (0.05, 0.2)
VARIANTS = 6
LOCK_HALF, LOCK_LENGTH = 0.052, 0.21     # what a cell stands for, in meters


def lock_width(t):
    """Half the width of a lock from its root (0) to its tip (1), compared with its widest place."""
    return np.interp(t, [0, 0.14, 0.32, 0.55, 0.78, 1], [0.62, 0.92, 1.0, 0.80, 0.46, 0])


def cell_uv(cell, across, t):
    """Texture place of a point of a lock. across: -1 to 1 at that height."""
    corner = np.array(CELLS)[cell]
    x = corner[..., 0] + CELL[0] * (0.5 + 0.44 * across * lock_width(t))
    y = corner[..., 1] + CELL[1] * (0.015 + 0.965 * t)
    return np.stack([x, y], axis=-1)


def value(x, y):
    """Smooth noise between -1 and 1 with a cell size of 1."""
    return noise(np.column_stack([np.ravel(x), np.ravel(y), np.zeros(np.size(x))]), 1.0).reshape(np.shape(x))


def paint_strands():
    """Color, normal and smoothness of the cells, as images of the full texture size."""
    color = np.zeros((SIZE, SIZE, 3), np.float32)
    normal = np.tile(np.array([0.5, 0.5, 1], np.float32), (SIZE, SIZE, 1))
    smooth = np.full((SIZE, SIZE), 0.4, np.float32)
    for n, (left, bottom) in enumerate(CELLS):
        x0, x1 = round(left * SIZE), min(round((left + CELL[0]) * SIZE), SIZE)
        y0, y1 = round(bottom * SIZE), min(round((bottom + CELL[1]) * SIZE), SIZE)
        gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        t = np.clip((gy / SIZE - bottom) / CELL[1], 0, 1)
        side = (gx / SIZE - left) / CELL[0] - 0.5
        # Strands run together towards the tip, like a wet brush.
        s = side / 0.44 / np.maximum(lock_width(t), 0.10)
        u, along, seed = np.clip(s, -1.5, 1.5) * LOCK_HALF, t * LOCK_LENGTH, n * 17.3
        w = u + 0.0050 * value(u * 20 + seed, along * 11) + 0.0016 * value(u * 70 + seed, along * 30)
        thick = value(w * 190 + seed, along * 3)
        fine = value(w * 430 + seed, along * 5)
        groove = np.minimum(np.abs(value(w * 78 + 7 + seed, along * 2.5)) * 5.5, 1)
        height = 0.0013 * thick + 0.0007 * fine + 0.0020 * groove
        mid = linear(FUR[n // VARIANTS]) * (0.88 + 0.24 * ((n * 5) % VARIANTS) / (VARIANTS - 1))
        light = np.clip(0.5 + 0.40 * thick + 0.24 * fine, 0, 1)[..., None]
        strand = mid * v(0.60, 0.54, 0.50) * (1 - light) + mid * v(1.42, 1.44, 1.42) * light
        # Dark at the root, where the lock above covers it, and bleached at the tip.
        tone = (0.66 + 0.34 * groove) * (0.40 + 0.60 * smoothstep(0.0, 0.48, t)) * (1 + 0.20 * smoothstep(0.55, 1.0, t))
        tone = tone * (1 - 0.22 * smoothstep(0.72, 1.05, np.abs(s)))
        color[y0:y1, x0:x1] = strand * tone[..., None]
        # Meters per pixel are not the same across and along.
        dx = np.gradient(height, axis=1) * SIZE * CELL[0] * 0.44 / LOCK_HALF
        dy = np.gradient(height, axis=0) * SIZE * CELL[1] / LOCK_LENGTH
        bump = normalize(np.dstack([-dx, -dy, np.ones_like(dx)]))
        normal[y0:y1, x0:x1] = bump * 0.5 + 0.5
        smooth[y0:y1, x0:x1] = 0.32 + 0.06 * fine - 0.10 * (1 - groove)
    return color, normal, smooth


# ---------------------------------------------------------------- locks

def belly_amount(p):
    d = np.sqrt((p[:, 0] / 0.60) ** 2 + ((p[:, 2] - 1.48) / 0.70) ** 2)
    return smoothstep(1.05, 0.40, d) * smoothstep(0.05, -0.30, p[:, 1])


def head_amount(p):
    """1 where the fur moves with the head, 0 where it moves with the body."""
    return smoothstep(0.06, -0.05, sh.hair_shell(p) - sh.body(p)) * smoothstep(2.02, 2.20, p[:, 2])


def fur_flow(p):
    """The way fur falls: away from the crown, along the arms and down everywhere else."""
    side = np.sign(p[:, 0])
    on_arm = (smoothstep(0.42, 0.66, np.abs(p[:, 0])) * (1 - head_amount(p)) * (p[:, 2] > 1.65))[:, None]
    along_arm = np.column_stack([side, np.zeros(len(p)), np.full(len(p), -0.45)])
    flow = v(0, 0, -1) * (1 - on_arm) + along_arm * on_arm
    top = smoothstep(2.62, 2.95, p[:, 2])[:, None]
    away = np.column_stack([p[:, 0], p[:, 1] - 0.02, np.zeros(len(p))])
    return flow * (1 - top) + (normalize(away) + v(0, 0, -0.3)) * top


class Locks:
    """Many locks at once, each one following the surface from its root and lifting off towards its tip."""
    STEPS = 12

    def __init__(self, field, roots, flow, length, width, thick, lift, shade, rank=0.5, closed=False, turn=0.22, down=0.0):
        n = len(roots)
        full = lambda a: np.broadcast_to(np.asarray(a, dtype=float), n).copy()
        self.length, self.width, self.thick, self.lift = (full(a) for a in (length, width, thick, lift))
        self.rank, self.closed = full(rank), np.full(n, closed)
        size = rng.uniform(0.80, 1.22, n)
        self.length *= size
        self.width *= size * rng.uniform(0.92, 1.10, n)
        self.lift *= rng.uniform(0.6, 1.5, n)
        self.bend = rng.uniform(-0.24, 0.24, n)
        family = np.clip(np.round(shade + rng.normal(0, 0.55, n)), 0, len(FUR) - 1).astype(int)
        self.cell = family * VARIANTS + rng.integers(0, VARIANTS, n)
        p = project(field, np.asarray(roots, dtype=float))
        self.root = p.copy()
        normal = gradient(field, p)
        way = self.tangent(np.broadcast_to(np.asarray(flow, dtype=float), (n, 3)), normal)
        a = rng.normal(0, turn, n)[:, None]
        way = way * np.cos(a) + np.cross(way, normal) * np.sin(a)
        path, ups = [p], [normal]
        for _ in range(self.STEPS):
            p = project(field, p + way * (self.length / self.STEPS)[:, None], 2)
            normal = gradient(field, p)
            way = self.tangent(normalize(way + v(0, 0, -down)), normal)
            path.append(p)
            ups.append(normal)
        self.path, self.up = np.array(path), np.array(ups)

    @staticmethod
    def tangent(way, normal):
        return normalize(way - np.einsum("ij,ij->i", way, normal)[:, None] * normal)

    def at(self, t):
        """Center line, side and up directions of every lock at one height."""
        i = min(int(t * self.STEPS), self.STEPS - 1)
        f = t * self.STEPS - i
        p = self.path[i] * (1 - f) + self.path[i + 1] * f
        up = normalize(self.up[i] * (1 - f) + self.up[i + 1] * f)
        along = normalize(self.path[i + 1] - self.path[i])
        side = normalize(np.cross(along, up))
        p = p + up * (-0.024 * (1 - t) ** 2 + self.lift * t ** 1.6)[:, None] + side * (self.bend * self.length * t ** 2)[:, None]
        return p, side, up

    def pick(self, chosen):
        out = object.__new__(Locks)
        for name, a in vars(self).items():
            setattr(out, name, a[:, chosen] if name in ("path", "up") else a[chosen])
        return out

    @staticmethod
    def together(groups):
        out = object.__new__(Locks)
        for name in vars(groups[0]):
            setattr(out, name, np.concatenate([getattr(g, name) for g in groups], axis=1 if name in ("path", "up") else 0))
        return out

    def mesh(self, rows, wider=1.0):
        """Pointed wedges with a ridge. rows: heights with three points each; the tip is one more point."""
        count, size = len(self.root), len(rows) * 3 + 1
        points, uv = np.empty((count, size, 3)), np.empty((count, size, 2))
        for r, t in enumerate(rows):
            p, side, up = self.at(t)
            wide = (self.width * wider * lock_width(t))[:, None]
            high = (self.thick * (0.35 + 0.65 * lock_width(t)))[:, None]
            for k, (x, y) in enumerate(((-1, -0.12), (0, 1), (1, -0.12))):
                points[:, r * 3 + k] = p + side * wide * x + up * high * y
                uv[:, r * 3 + k] = cell_uv(self.cell, x, t)
        points[:, -1] = self.at(1.0)[0]
        uv[:, -1] = cell_uv(self.cell, 0, 1.0)
        faces = []
        for c in range(count):
            o = c * size
            for r in range(len(rows) - 1):
                left, mid, right = o + r * 3, o + r * 3 + 1, o + r * 3 + 2
                faces += [(left, mid, mid + 3, left + 3), (mid, right, right + 3, mid + 3)]
                # Nobody sees the underside of a root that lies on the body.
                if self.closed[c] or r > 0:
                    faces.append((right, left, left + 3, right + 3))
            left, tip = o + (len(rows) - 1) * 3, o + size - 1
            faces += [(left, left + 1, tip), (left + 1, left + 2, tip), (left + 2, left, tip)]
        return points.reshape(-1, 3), faces, uv.reshape(-1, 2), np.repeat(np.arange(count), size)

    def fine_mesh(self, rows=9, across=7):
        """Rounded locks for the bake."""
        s = np.linspace(-1, 1, across)
        points, uv = [], []
        for t in np.linspace(0, 0.985, rows):
            p, side, up = self.at(t)
            wide = self.width * lock_width(t)
            high = self.thick * (0.35 + 0.65 * lock_width(t))
            for x in s:
                points.append(p + side * (wide * x)[:, None] + up * (high * (0.9 - 1.1 * x * x))[:, None])
                uv.append(cell_uv(self.cell, x, t))
        points, uv = np.array(points).transpose(1, 0, 2), np.array(uv).transpose(1, 0, 2)
        size = rows * across
        one = np.array([(r * across + k, r * across + k + 1, (r + 1) * across + k + 1, (r + 1) * across + k)
                        for r in range(rows - 1) for k in range(across - 1)])
        faces = (one[None] + np.arange(len(points))[:, None, None] * size).reshape(-1, 4)
        return points.reshape(-1, 3), faces, uv.reshape(-1, 2)


def shade_at(p):
    return 1.25 + 3.4 * belly_amount(p) - 0.75 * head_amount(p)


def under_color(p):
    """The fur between the locks: the same colors, darker."""
    colors = np.array([linear(c) for c in FUR])
    shade = np.clip(shade_at(p), 0, len(FUR) - 1)
    return (0.55 + 0.25 * belly_amount(p))[:, None] * np.column_stack([np.interp(shade, np.arange(len(FUR)), colors[:, k]) for k in range(3)])


def on_skin(p, margin):
    in_front = p[:, 1] < -0.05
    return (in_front & (sh.face_outline(p) < margin)) | (sh.ears(p) < margin * 0.6)


def baked_locks(surface):
    """Small locks close together. They only exist in the texture."""
    belly = belly_amount(surface)
    centers = sh.scatter(surface, 0.037 - 0.005 * belly)
    centers = centers[~on_skin(centers, -0.03) & (np.abs(centers[:, 0]) < 1.285) & (centers[:, 2] > 0.31)]
    b = belly_amount(centers)
    return Locks(sh.fur, centers, fur_flow(centers), 0.165, 0.033 + 0.006 * b, 0.013 - 0.006 * b,
                 0.018 - 0.004 * b, shade_at(centers), turn=0.20)


def fringe(p, length):
    """Over the forehead the locks end just past the hairline, so they don't cover his brows."""
    above = smoothstep(2.62, 2.72, p[:, 2]) * (p[:, 1] < -0.05)
    return length * (1 - above) + np.minimum(length, np.maximum(sh.face_outline(p), 0.05) + 0.022) * above


def ring(count, jitter=0.22):
    return (np.arange(count) + rng.uniform(-jitter, jitter, count)) * 2 * math.pi / count


def real_locks(surface):
    """The locks that are geometry. A higher rank survives in more levels of detail."""
    groups = []
    # Body, arms and legs. The belly stays short-haired.
    q = np.abs(surface[:, 0])
    limb = np.maximum(smoothstep(0.5, 0.7, q) * (surface[:, 2] > 1.6), smoothstep(1.0, 0.8, surface[:, 2]))
    c = sh.scatter(surface, 0.130 - 0.012 * limb)
    b, h = belly_amount(c), head_amount(c)
    c = c[(b < 0.30) & (h < 0.25) & (np.abs(c[:, 0]) < 1.09) & (c[:, 2] > 0.50) & ~on_skin(c, 0.06)]
    # On top of the shoulders they would stay up in the air when his arms go down. His hair hangs over that place.
    c = c[~((np.abs(c[:, 0]) > 0.28) & (np.abs(c[:, 0]) < 0.60) & (c[:, 2] > 2.20))]
    groups.append(Locks(sh.fur, c, fur_flow(c), 0.265, 0.062, 0.024, 0.034, shade_at(c), rng.uniform(0, 0.8, len(c)), turn=0.28))
    # Head. These hang from the head alone: following his shoulders, they would stick out when his arms go down.
    c = sh.scatter(surface, 0.094)
    c = c[(head_amount(c) >= 0.5) & ~on_skin(c, 0.075) & (c[:, 2] > 2.16)]
    groups.append(Locks(sh.hair_shell, c, fur_flow(c) * (0.35, 0.35, 1) + v(0, 0, -0.5), fringe(c, 0.225), 0.050, 0.024, 0.026, shade_at(c),
                        rng.uniform(0.1, 0.9, len(c)), True))
    # A tuft that stands up on the crown.
    a = ring(12)
    r = np.tile([0.095, 0.050, 0.012], 4)
    c = np.column_stack([r * np.cos(a), 0.01 + r * np.sin(a), np.full(12, 3.02)])
    flow = np.column_stack([np.cos(a) * r / 0.05, np.sin(a) * r / 0.05 + 0.7, np.zeros(12)])
    groups.append(Locks(sh.fur, c, flow, 0.200, 0.052, 0.026, 0.070, 0.6, 0.95, True))
    # The hairline. Locks start behind the edge of the face and fall over it.
    rim, flow = [], []
    for a in np.linspace(0, 2 * math.pi, 46, endpoint=False):
        way = v(math.sin(a), 0, math.cos(a))
        lo, hi = 0.0, 0.7
        for _ in range(30):
            mid = (lo + hi) / 2
            inside = sh.face_outline((v(0, 0, 2.46) + way * mid)[None])[0] < 0.070
            lo, hi = (mid, hi) if inside else (lo, mid)
        p = v(0, -0.6, 2.46) + way * lo
        if p[2] < 2.21:     # the beard takes over
            continue
        for _ in range(60):
            p[1] += max(sh.hair_shell(p[None])[0], 0) * 0.8
        rim.append(p)
        side = np.sign(p[0]) if abs(p[0]) > 0.02 else 0
        above = float(smoothstep(2.66, 2.80, p[2]))
        flow.append(v(side * (0.40 * above - 0.22 * (1 - above)), 0, -1.0))
    n = len(rim)
    groups.append(Locks(sh.hair_shell, np.array(rim), np.array(flow), fringe(np.array(rim), 0.180), 0.046, 0.024, 0.022, 0.7,
                        np.where(np.arange(n) % 2, 0.96, 0.75), True, 0.12))
    # The beard, in rows that hang free under the chin.
    hang = lambda p: sh.hair_shell(np.column_stack([p[:, 0], p[:, 1], np.maximum(p[:, 2], 2.17)]))
    for z, count, reach, long, up in ((2.235, 13, 1.45, 0.19, 0.030), (2.175, 14, 1.55, 0.20, 0.022), (2.115, 13, 1.45, 0.17, 0.012)):
        a = np.linspace(-reach, reach, count) + rng.uniform(-0.04, 0.04, count)
        c = np.column_stack([0.40 * np.sin(a), -0.03 - 0.40 * np.cos(a), np.full(count, z)])
        groups.append(Locks(hang, c, v(0, 0, -1), long * (1 - 0.18 * np.abs(a) / reach), 0.052, 0.027, up, 0.8,
                            np.where(np.arange(count) % 2, 0.97, 0.7), True, 0.14))
    # Ragged cuffs over the hands and the feet.
    for side in (-1, 1):
        for x, count, long in ((1.175, 14, 0.20), (1.085, 13, 0.21)):
            a = ring(count)
            c = np.column_stack([np.full(count, side * x), 0.04 + 0.22 * np.cos(a), 2.05 + 0.22 * np.sin(a)])
            groups.append(Locks(lambda p: sh.arm(p, 0.7), c, v(side, 0, 0), long, 0.058, 0.028, 0.034, 1.2,
                                np.where(np.arange(count) % 2, 0.94, 0.6), True, 0.12))
        for z, count, long in ((0.440, 18, 0.215), (0.530, 17, 0.215)):
            a = ring(count)
            c = np.column_stack([side * (0.455 + 0.36 * np.cos(a)), 0.07 + 0.36 * np.sin(a), np.full(count, z)])
            groups.append(Locks(lambda p: sh.leg(p, 0.8), c, v(0, 0, -1), long, 0.066, 0.030, 0.036, 1.2,
                                np.where(np.arange(count) % 2, 0.94, 0.6), True, 0.12))
    return Locks.together(groups)


# ---------------------------------------------------------------- sculpts for the bake

def skin_paint(p, field):
    """Painted resin like the adventurer: warm where the skin is thin, with faint blotches."""
    q = np.abs(p[:, 0])
    x, y, z = p.T
    head = z > 2.0
    front = smoothstep(-0.20, -0.36, y)
    at = lambda cx, cz, rx, rz: np.exp(-(((q - cx) / rx) ** 2 + ((z - cz) / rz) ** 2))
    on_face = head & (q < 0.36)
    warm = on_face * front * (0.55 * at(0.215, 2.445, 0.075, 0.050) + 0.22 * at(0.0, 2.535, 0.150, 0.055)
                              + 0.18 * at(0.0, 2.24, 0.16, 0.05))
    warm = warm + (head & (q >= 0.36) & (q < 0.6)) * 0.40 * smoothstep(-0.08, -0.11, y)
    for i in range(4):      # fingertips and knuckles
        _, b, c = sh.finger_points(i)
        for place, r, much in ((c, 0.085, 0.42), (b, 0.070, 0.25)):
            warm = warm + much * np.exp(-np.sum((np.column_stack([q, y, z]) - place) ** 2, axis=1) / r ** 2)
    warm = warm + 0.42 * np.exp(-np.sum((np.column_stack([q, y, z]) - sh.THUMB[2]) ** 2, axis=1) / 0.085 ** 2)
    for tx, ty, r in sh.TOES:
        warm = warm + 0.42 * np.exp(-np.sum((np.column_stack([q, y, z]) - v(tx, ty - r * 0.5, r)) ** 2, axis=1) / (r * 0.95) ** 2)
    warm = np.clip(warm, 0, 0.75)[:, None]
    color = linear(SKIN) * (1 - warm) + linear(BLUSH) * warm
    upper, lower = sh.mouth(np.clip(x / sh.MOUTH_HALF, -1, 1))
    gap = np.hypot(np.maximum(np.maximum(z - upper, lower - z), 0), np.maximum(q - sh.MOUTH_HALF, 0) * 0.8)
    lip = (smoothstep(0.022, 0.002, gap) * on_face * front * 0.75)[:, None]
    color = color * (1 - lip) + linear(LIP) * lip
    hole = smoothstep(0.012, -0.004, sh.nostrils(p))[:, None] * 0.85 * on_face[:, None]
    color = color * (1 - hole) + linear(MOUTH) * hole
    return color * (1 + 0.050 * noise(p, 0.055) + 0.045 * noise(p, 0.020))[:, None]


def skin_sculpt(name, field, low, high, voxel):
    points, faces = sh.extract(field, low, high, voxel)
    points = points + gradient(field, points) * (0.0018 * noise(points, 0.11))[:, None]
    return new_object(name, points, faces, skin_paint(points, field))


# ---------------------------------------------------------------- skeleton and weights

BONES = [  # name, parent, head, tail
    ("Hips", None, (0, 0.03, 1.12), (0, 0.03, 1.30)),
    ("Spine", "Hips", (0, 0.03, 1.30), (0, 0.04, 1.54)),
    ("Spine1", "Spine", (0, 0.04, 1.54), (0, 0.05, 1.80)),
    ("Spine2", "Spine1", (0, 0.05, 1.80), (0, 0.05, 2.12)),
    ("Neck", "Spine2", (0, 0.05, 2.12), (0, 0.03, 2.28)),
    ("Head", "Neck", (0, 0.03, 2.28), (0, 0.03, 2.98)),
]
for _s, _n in ((1, "Left"), (-1, "Right")):
    def _m(p, s=_s):
        return (p[0] * s, p[1], p[2])
    _leg = [(0.36, 0.05, 1.08), (0.415, 0.035, 0.68), (0.47, 0.08, 0.24), (0.56, -0.30, 0.07), (0.58, -0.55, 0.07)]
    _arm = [(0.10, 0.05, 2.10), (0.38, 0.04, 2.10), (0.84, 0.045, 2.075), (1.27, 0.04, 2.05), (1.46, 0.04, 2.05)]
    for _i, (_b, _p) in enumerate((("Shoulder", "Spine2"), ("Arm", _n + "Shoulder"), ("ForeArm", _n + "Arm"),
                                   ("Hand", _n + "ForeArm"))):
        BONES.append((_n + _b, _p, _m(_arm[_i]), _m(_arm[_i + 1])))
    for _i, (_b, _p) in enumerate((("UpLeg", "Hips"), ("Leg", _n + "UpLeg"), ("Foot", _n + "Leg"),
                                   ("ToeBase", _n + "Foot"))):
        BONES.append((_n + _b, _p, _m(_leg[_i]), _m(_leg[_i + 1])))
    for _f, _pts in [("Thumb", sh.THUMB)] + [(f, sh.finger_points(i)) for i, f in
                                             enumerate(("Index", "Middle", "Ring", "Pinky"))]:
        BONES.append((_n + "Hand" + _f + "1", _n + "Hand", _m(_pts[0]), _m(_pts[1])))
        BONES.append((_n + "Hand" + _f + "2", _n + "Hand" + _f + "1", _m(_pts[1]), _m(_pts[2])))
PREFIX = "mixamorig:"


def build_skeleton():
    data = bpy.data.armatures.new("BigFootSkeleton")
    obj = link(bpy.data.objects.new("BigFootSkeleton", data))
    activate(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, head, tail in BONES:
        b = data.edit_bones.new(PREFIX + name)
        b.head, b.tail = head, tail
        if parent:
            b.parent = data.edit_bones[PREFIX + parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def assign(obj, weights):
    names = list(weights)
    count = len(obj.data.vertices)
    w = np.column_stack([np.broadcast_to(weights[n], count) for n in names]).astype(float)
    # Unity uses up to four bones per point.
    if w.shape[1] > 4:
        order = np.argsort(-w, axis=1)[:, 4:]
        np.put_along_axis(w, order, 0, axis=1)
    w[w < 0.01] = 0
    w /= np.maximum(w.sum(axis=1, keepdims=True), 1e-9)
    for k, n in enumerate(names):
        group = obj.vertex_groups.new(name=PREFIX + n)
        for i in np.nonzero(w[:, k])[0]:
            group.add([int(i)], float(w[i, k]), "REPLACE")


def fur_weights(p):
    q, z = np.abs(p[:, 0]), p[:, 2]
    head = head_amount(p)
    neck = head * (1 - head) * 2
    body = 1 - head
    arm = smoothstep(0.34, 0.66, q) * smoothstep(1.62, 1.86, z) * body
    shoulder = smoothstep(0.16, 0.42, q) * smoothstep(1.70, 2.02, z) * (body - arm) * 0.7
    leg = smoothstep(-0.07, 0.15, sh.torso(p) - sh.leg(p)) * smoothstep(1.28, 0.86, z)
    leg = np.maximum(leg, smoothstep(0.86, 0.72, z))
    forearm, shin = smoothstep(0.68, 1.00, q), smoothstep(0.84, 0.52, z)
    rest = np.clip(body - arm - shoulder - leg, 0, 1)
    chain = [("Hips", 1.20), ("Spine", 1.42), ("Spine1", 1.68), ("Spine2", 1.95)]
    weights = {n: rest * np.interp(z, [h for _, h in chain], np.eye(4)[k]) for k, (n, _) in enumerate(chain)}
    weights["Neck"], weights["Head"] = neck, head - neck
    for side, name in ((1, "Left"), (-1, "Right")):
        mine = p[:, 0] * side > 0
        weights[name + "Shoulder"] = shoulder * mine
        weights[name + "Arm"] = arm * (1 - forearm) * mine
        weights[name + "ForeArm"] = arm * forearm * mine
        weights[name + "UpLeg"] = leg * (1 - shin) * mine
        weights[name + "Leg"] = leg * shin * mine
    return weights


def hand_weights(p):
    """For his left hand."""
    chains = [("Thumb", sh.THUMB, 0.09)] + [(n, sh.finger_points(i), sh.FINGERS[i][1]) for i, n in
                                            enumerate(("Index", "Middle", "Ring", "Pinky"))]
    distance = np.column_stack([np.minimum(sh.capsule(p, c[0], c[1], r, r), sh.capsule(p, c[1], c[2], r, r))
                                for _, c, r in chains])
    # Neighbouring fingers share a point only where they touch at the root.
    near = np.exp(-(distance - distance.min(axis=1, keepdims=True)) / 0.012)
    near /= near.sum(axis=1, keepdims=True)
    weights = {"LeftHand": np.zeros(len(p))}
    for k, (name, c, r) in enumerate(chains):
        first, second = c[1] - c[0], c[2] - c[1]
        bent = smoothstep(-0.05, 0.60, (p - c[0]) @ first / (first @ first))
        end = smoothstep(-0.45, 0.45, (p - c[1]) @ normalize(normalize(first) + normalize(second)) / r)
        weights["LeftHand" + name + "1"] = near[:, k] * bent * (1 - end)
        weights["LeftHand" + name + "2"] = near[:, k] * bent * end
        weights["LeftHand"] += near[:, k] * (1 - bent)
    return weights


def foot_weights(p):
    toe = smoothstep(-0.18, -0.38, p[:, 1])
    return {"LeftFoot": 1 - toe, "LeftToeBase": toe}


# ---------------------------------------------------------------- texture layout

DENSITY = {"Fur": 0.80, "Face": 1.75, "Mouth": 0.8, "Ear": 1.2, "Hand": 1.15, "Foot": 1.0, "Eye": 3.0}


def cut_fur(obj):
    """Seams that split the fur into the front and back of the torso, head, arms and legs."""
    mesh = obj.data
    p = np.array([f.center[:] for f in mesh.polygons])
    q = np.abs(p[:, 0])
    arm = (sh.arm(p) < sh.torso(p)) & (q > 0.42) & (p[:, 2] > 1.6)
    leg = (sh.leg(p) < sh.torso(p)) & (p[:, 2] < 1.12)
    head = (head_amount(p) > 0.5) & ~arm
    part = np.where(head, 1, np.where(arm, 2, np.where(leg, 3, 0)))
    region = part * 4 + (p[:, 1] > 0.05) * 2 + ((part >= 2) & (p[:, 0] > 0))
    edges = {}
    for f in mesh.polygons:
        for key in f.edge_keys:
            edges.setdefault(key, []).append(f.index)
    around = [[] for _ in mesh.polygons]
    for both in edges.values():
        if len(both) == 2:
            around[both[0]].append(both[1])
            around[both[1]].append(both[0])
    for _ in range(6):      # straighten the borders
        region = np.array([np.bincount(region[near + [i]], minlength=16).argmax() if near else region[i]
                           for i, near in enumerate(around)])
    for e in mesh.edges:
        both = edges.get(e.key, ())
        e.use_seam = bool(len(both) == 2 and region[both[0]] != region[both[1]])


def lay_out(parts):
    for name, obj in parts.items():
        activate(obj)
        if not obj.data.uv_layers:
            obj.data.uv_layers.new(name="UVMap")
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        if name in ("Ear", "Hand", "Foot"):
            bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=0.0)
        elif name != "Eye":
            bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0)
        bpy.ops.object.mode_set(mode="OBJECT")
        # Every part gets its share of pixels per meter.
        mesh = obj.data
        uv = np.empty(len(mesh.loops) * 2, dtype=np.float32)
        mesh.uv_layers["UVMap"].data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        flat = sum(abs(sum(uv[a][0] * uv[b][1] - uv[b][0] * uv[a][1] for a, b in
                           zip(f.loop_indices, list(f.loop_indices)[1:] + [f.loop_start])) / 2) for f in mesh.polygons)
        uv *= math.sqrt(sum(f.area for f in mesh.polygons) / flat) * DENSITY[name]
        mesh.uv_layers["UVMap"].data.foreach_set("uv", uv.ravel())
    everything = list(parts.values())
    activate(*everything)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="ADD", margin=0.016)
    bpy.ops.object.mode_set(mode="OBJECT")
    for obj in everything:
        layer = obj.data.uv_layers["UVMap"].data
        uv = np.empty(len(layer) * 2, dtype=np.float32)
        layer.foreach_get("uv", uv)
        layer.foreach_set("uv", uv * 0.795)


# ---------------------------------------------------------------- bake

def plain_material(name):
    mat = bpy.data.materials.new(name)
    if mat.node_tree is None:
        mat.use_nodes = True
    mat.node_tree.nodes.clear()
    out = mat.node_tree.nodes.new("ShaderNodeOutputMaterial")
    return mat, mat.node_tree.nodes, mat.node_tree.links, out


def paint_material(emission):
    """The colors of a sculpt, or its surface with pores."""
    mat, nodes, links, out = plain_material("Paint")
    if emission:
        attribute, shader = nodes.new("ShaderNodeAttribute"), nodes.new("ShaderNodeEmission")
        attribute.attribute_name = "Paint"
        links.new(attribute.outputs["Color"], shader.inputs["Color"])
    else:
        shader, bump = nodes.new("ShaderNodeBsdfDiffuse"), nodes.new("ShaderNodeBump")
        coords, pores = nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeTexNoise")
        pores.inputs["Scale"].default_value, pores.inputs["Detail"].default_value = 85, 3
        bump.inputs["Strength"].default_value, bump.inputs["Distance"].default_value = 0.30, 0.0016
        links.new(coords.outputs["Object"], pores.inputs["Vector"])
        links.new(pores.outputs[0], bump.inputs["Height"])
        links.new(bump.outputs[0], shader.inputs["Normal"])
    links.new(shader.outputs[0], out.inputs["Surface"])
    return mat


def strand_material(emission, color, normal):
    mat, nodes, links, out = plain_material("Strands")
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = color if emission else normal
    shader = nodes.new("ShaderNodeEmission" if emission else "ShaderNodeBsdfDiffuse")
    if emission:
        links.new(texture.outputs["Color"], shader.inputs["Color"])
    else:
        convert = nodes.new("ShaderNodeNormalMap")
        links.new(texture.outputs["Color"], convert.inputs["Color"])
        links.new(convert.outputs[0], shader.inputs["Normal"])
    links.new(shader.outputs[0], out.inputs["Surface"])
    return mat


def image_from(name, array):
    """A linear float image that only the bake uses."""
    image = bpy.data.images.new(name, SIZE, SIZE, float_buffer=True, is_data=True)
    image.pixels.foreach_set(np.dstack([array, np.ones((SIZE, SIZE))]).astype(np.float32).ravel())
    image.update()
    return image


def pixels(image):
    size = image.size[0]
    a = np.empty(size * size * 4, dtype=np.float32)
    image.pixels.foreach_get(a)
    return a.reshape(size, size, 4)


def doubled(a):
    """An image of twice the size, with soft steps."""
    for axis in (0, 1):
        a = np.repeat(a, 2, axis=axis)
        a = a * 0.5 + (np.roll(a, 1, axis) + np.roll(a, -1, axis)) * 0.25
    return a


def bake(pairs, strands):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.use_denoising = False
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.light_settings.distance = 0.35
    scene.render.bake.normal_g = "POS_Y"
    color, normal = image_from("StrandColor", strands[0]), image_from("StrandNormal", strands[1])
    kinds = {}
    # Shade changes slowly, so half the size is enough for it.
    for kind, samples, size in (("EMIT", 3, SIZE), ("NORMAL", 8, SIZE), ("AO", 24, SIZE // 2)):
        image = bpy.data.images.new("Bake" + kind, size, size, alpha=True, float_buffer=True, is_data=True)
        image.generated_color = (0, 0, 0, 0)
        target, nodes, _, _ = plain_material("Target")
        node = nodes.new("ShaderNodeTexImage")
        node.image = image
        nodes.active = node
        scene.cycles.samples = samples
        for high in [one for _, one, _ in pairs if one]:
            high.data.materials[0] = paint_material(kind == "EMIT")
            if len(high.data.materials) > 1:
                high.data.materials[1] = strand_material(kind == "EMIT", color, normal)
        for low, high, reach in pairs:
            # The small locks only exist in the texture of the fur, so they must not leave a torn shade on the skin.
            for _, other, _ in pairs:
                if other and len(other.data.materials) > 1:
                    other.hide_render = other is not high
            low.data.materials.clear()
            if high is None:    # it brings its own colors
                own = paint_material(kind == "EMIT")
                node = own.node_tree.nodes.new("ShaderNodeTexImage")
                node.image = image
                own.node_tree.nodes.active = node
                low.data.materials.append(own)
                activate(low)
                bpy.ops.object.bake(type=kind, use_selected_to_active=False, use_clear=False, margin=0)
                low.data.materials.clear()
                continue
            low.data.materials.append(target)
            activate(high, low)
            bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=reach, max_ray_distance=reach * 2.2,
                                use_clear=False, margin=0)
            low.data.materials.clear()
        kinds[kind] = pixels(image)
        log("baked", kind)
    return kinds


def spread(image, covered, background, steps=14):
    """Extends the islands into the empty pixels around them."""
    color, covered = image * covered[..., None], covered.astype(np.float32)
    for _ in range(steps):
        total, weight = np.zeros_like(color), np.zeros_like(covered)
        for axis in (0, 1):
            for step in (-1, 1):
                w = np.roll(covered, step, axis)
                total += np.roll(color, step, axis) * w[..., None]
                weight += w
        grow = (covered == 0) & (weight > 0)
        color[grow] = total[grow] / weight[grow][:, None]
        covered[grow] = 1
    color[covered == 0] = background
    return color


def eye_paint(place):
    """Dark brown iris with a small soft light reflected in it. place: x and z on the eye, from -1 to 1."""
    x, z = place[..., 0], place[..., 1]
    r = np.hypot(x, z)
    glow = (smoothstep(0.35, 0.8, r) * smoothstep(0.5, -0.6, z))[..., None]
    color = linear(EYE) * (1 - glow) + linear("4A2715") * glow
    light = 0.75 * smoothstep(0.24, 0.04, np.hypot(x + 0.28, z - 0.34))[..., None]
    return color * (1 - light) + linear("F2E8D8") * light


def finish(baked, strands, eye):
    """Puts the baked islands and the strands into one color, one normal and one smoothness image."""
    covered = baked["EMIT"][..., 3] > 0.5
    ao = doubled(spread(baked["AO"][..., :3], baked["AO"][..., 3] > 0.5, 1))[..., :1]
    color = spread(baked["EMIT"][..., :3], covered, linear(FUR[1]))
    normal = spread(baked["NORMAL"][..., :3], covered, (0.5, 0.5, 1))
    # A step of one pixel would show as stitches up close.
    flat = normal[..., :2] * 2 - 1
    for axis in (0, 1):
        flat = flat * 0.6 + (np.roll(flat, 1, axis) + np.roll(flat, -1, axis)) * 0.2
    flat *= np.minimum(1, 0.72 / np.maximum(np.linalg.norm(flat, axis=2, keepdims=True), 1e-6))
    normal = np.dstack([flat, np.sqrt(1 - np.sum(flat ** 2, axis=2))]) * 0.5 + 0.5
    # Skin is lighter than fur and reflects a little more.
    light = color.max(axis=2)
    smooth = np.where(light > 0.45, 0.44, 0.34)
    # Some of the shade goes into the color, so it survives on Low quality without SSAO.
    color = color * (v(0.30, 0.22, 0.18) + v(0.70, 0.78, 0.82) * np.clip(ao * 1.08, 0, 1))
    # The eye has no sculpt: it is painted directly.
    gy, gx = np.mgrid[0:SIZE, 0:SIZE]
    where = np.stack([(gx + 0.5) / SIZE, (gy + 0.5) / SIZE], axis=-1)
    middle, across, upward = eye
    place = np.stack([(where - middle) @ (across - middle) / ((across - middle) @ (across - middle)),
                      (where - middle) @ (upward - middle) / ((upward - middle) @ (upward - middle))], axis=-1)
    m = np.hypot(place[..., 0], place[..., 1]) < 1.22
    color[m], normal[m], smooth[m] = eye_paint(place[m]), (0.5, 0.5, 1), 0.80
    edge = (gx >= round(0.8 * SIZE)) | (gy >= round(0.8 * SIZE))
    color[edge], normal[edge], smooth[edge] = strands[0][edge], strands[1][edge], strands[2][edge]
    return color, normal, smooth


def save_png(name, rgba, data):
    image = bpy.data.images.new(name, SIZE, SIZE, alpha=True, is_data=data)
    image.alpha_mode = "CHANNEL_PACKED"
    image.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(OUT, name + ".png")
    image.file_format = "PNG"
    image.save()
    return image


def game_material(color, normal, smooth):
    srgb = np.where(color <= 0.0031308, color * 12.92, 1.055 * np.maximum(color, 1e-8) ** (1 / 2.4) - 0.055)
    # The alpha channel holds smoothness, not transparency.
    base = save_png("BigFoot_BaseColor", np.dstack([srgb, smooth]), False)
    bumps = save_png("BigFoot_Normal", np.dstack([normal, np.ones((SIZE, SIZE))]), True)
    mat, nodes, links, out = plain_material("BigFoot")
    mat.name = "BigFoot"
    shader, colors, bump, convert, invert = (nodes.new("ShaderNode" + n) for n in (
        "BsdfPrincipled", "TexImage", "TexImage", "NormalMap", "Math"))
    colors.image, bump.image = base, bumps
    invert.operation = "SUBTRACT"
    invert.inputs[0].default_value = 1
    for n, (node, place) in enumerate(((shader, (0, 0)), (colors, (-700, 150)), (bump, (-700, -200)), (convert, (-300, -200)),
                                       (invert, (-300, 0)), (out, (300, 0)))):
        node.location = place
    links.new(colors.outputs["Color"], shader.inputs["Base Color"])
    links.new(colors.outputs["Alpha"], invert.inputs[1])
    links.new(invert.outputs[0], shader.inputs["Roughness"])
    links.new(bump.outputs["Color"], convert.inputs["Color"])
    links.new(convert.outputs[0], shader.inputs["Normal"])
    links.new(shader.outputs[0], out.inputs["Surface"])
    mat.use_backface_culling = True
    return mat


# ---------------------------------------------------------------- levels of detail

# Share of the skin and fur surface that stays, lowest rank of the locks that stay, how much wider they get, their rows.
LEVELS = [
    (1.00, 0.00, 1.00, (0.0, 0.36, 0.70)),
    (0.52, 0.30, 1.12, (0.0, 0.50)),
    (0.24, 0.66, 1.35, (0.0,)),
    (0.085, 0.93, 1.70, (0.0,)),
]


def reduced(obj, share, name):
    c = copy_of(obj, name)
    if share < 1:
        activate(c)
        m = c.modifiers.new("Decimate", "DECIMATE")
        m.ratio = share
        bpy.ops.object.modifier_apply(modifier=m.name)
        c.data.polygons.foreach_set("use_smooth", np.ones(len(c.data.polygons), dtype=bool))
    return c


def other_side(obj, name, mirror=True):
    """The same part on his right, using the same pixels."""
    c = copy_of(obj, name)
    p = coordinates(c)
    if mirror:
        set_coordinates(c, p * (-1, 1, 1))
        c.data.flip_normals()
        for group in c.vertex_groups:
            group.name = group.name.replace("Left", "Right")
    else:
        set_coordinates(c, p - (2 * sh.EYE_AT[0], 0, 0))
    return c


def arms_down(p, weight):
    """Where points go when he lowers his arms. weight: how much each one moves with its arm."""
    side = np.where(p[:, 0] > 0, 1, -1)
    x, z = p[:, 0] * side - 0.38, p[:, 2] - 2.10
    c, s = math.cos(math.radians(70)), math.sin(math.radians(70))
    turned = np.column_stack([(0.38 + x * c + z * s) * side, p[:, 1], 2.10 - x * s + z * c])
    return p + (turned - p) * weight[:, None]


def attached(locks, fur):
    """True for the locks whose root stays in the fur, with the arms up and with the arms down."""
    arms = {g.index for g in fur.vertex_groups if g.name.endswith("Arm")}
    skin = coordinates(fur)
    skin_weight = np.array([sum(g.weight for g in p.groups if g.group in arms) for p in fur.data.vertices])
    roots = locks.at(0)[0]
    weights = fur_weights(locks.root)
    total = sum(weights.values())
    root_weight = sum(w for name, w in weights.items() if name.endswith("Arm")) / total
    faces = [tuple(f.vertices) for f in fur.data.polygons]
    good = np.ones(len(roots), dtype=bool)
    for a, b in ((skin, roots), (arms_down(skin, skin_weight), arms_down(roots, root_weight))):
        tree = BVHTree.FromPolygons(a.tolist(), faces)
        for i, p in enumerate(b):
            near, normal, _, _ = tree.find_nearest(Vector(p))
            good[i] &= (Vector(p) - near).dot(normal) < 0.006
    return good


def level(n, parts, locks):
    share, rank, wider, rows = LEVELS[n]
    pieces = []
    for name, obj in parts.items():
        # Small parts lose their shape before big ones do.
        share_here = max(share, {"Fur": (1, 0.54, 0.34, 0.12)[n], "Eye": 0.3, "Mouth": 0.3, "Hand": 0.15, "Foot": 0.10}.get(name, 0))
        piece = reduced(obj, share_here, name + str(n))
        pieces.append(piece)
        if name == "Fur":
            fur = piece
        if name in ("Ear", "Hand", "Foot", "Eye"):
            pieces.append(other_side(piece, name + "Right" + str(n), name != "Eye"))
    kept = locks.pick(locks.rank >= rank)
    held = attached(kept, fur)
    kept = kept.pick(held)
    points, faces, uv, owner = kept.mesh(rows, wider)
    piece = new_object("Locks" + str(n), points, faces, uv=uv)
    # A lock moves as one piece, with the skin at its root.
    assign(piece, {k: w[owner] for k, w in fur_weights(kept.root).items()})
    pieces.append(piece)
    counts = "%d locks, %d left out" % (len(kept.root), (~held).sum())
    obj = joined(pieces, "BigFoot_LOD%d" % n)
    log(obj.name, triangles(obj), "triangles,", len(obj.data.vertices), "points,", counts)
    return obj


# ---------------------------------------------------------------- main

def main():
    path = os.path.join(OUT, "BigFoot.blend")
    if os.path.exists(path) and "--replace" not in ARGS:
        sys.exit(path + " exists and may have been edited by hand. Use --replace, or another folder with --out.")
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.scene.unit_settings.system = "METRIC"

    surface, surface_faces = sh.extract(sh.fur, (-1.45, -0.78, 0.2), (1.45, 0.78, 3.1), 0.014)
    small, locks = baked_locks(surface), real_locks(surface)
    log(len(small.root), "small locks,", len(locks.root), "locks")

    # The game mesh, his left side only for the parts that come in pairs.
    parts = {"Fur": quad_mesh("Fur", sh.fur, (-1.45, -0.78, 0.2), (1.45, 0.78, 3.1), 0.020, 2000)}
    parts["Face"], parts["Mouth"] = face_mesh()
    parts["Ear"] = quad_mesh("Ear", sh.ears, (0.30, -0.20, 2.45), (0.50, 0.08, 2.80), 0.008, 130)
    parts["Hand"] = quad_mesh("Hand", sh.hands, (0.90, -0.50, 1.65), (1.95, 0.45, 2.32), 0.012, 760)
    parts["Foot"] = quad_mesh("Foot", sh.feet, (0.10, -0.70, -0.05), (1.10, 0.50, 0.75), 0.014, 560)
    places, points, faces = eye_mesh(4, 32)
    parts["Eye"] = new_object("Eye", points, faces, uv=places)
    p = {n: coordinates(o) for n, o in parts.items()}
    # Faces that nobody can see: inside the fur, or fur inside the skin.
    without_faces(parts["Fur"], (sh.face_plain(p["Fur"]) < -0.03) | (sh.hands(p["Fur"]) < -0.02) | (sh.feet(p["Fur"]) < -0.02))
    # Wrists and ankles reach further in, so no gap opens when they bend.
    for n, margin in (("Face", -0.035), ("Ear", -0.035), ("Hand", -0.09), ("Foot", -0.09)):
        without_faces(parts[n], sh.fur(p[n]) < margin)
    p = {n: coordinates(o) for n, o in parts.items()}
    assign(parts["Fur"], fur_weights(p["Fur"]))
    assign(parts["Hand"], hand_weights(p["Hand"]))
    assign(parts["Foot"], foot_weights(p["Foot"]))
    for n in ("Face", "Mouth", "Ear", "Eye"):
        assign(parts[n], {"Head": 1.0})
    cut_fur(parts["Fur"])
    lay_out(parts)
    layer = parts["Eye"].data.uv_layers["UVMap"].data
    corner = {l.vertex_index: np.array(layer[l.index].uv) for l in parts["Eye"].data.loops}
    # The eye was laid out from its front view, so three of its points say where that is.
    fit = np.linalg.lstsq(np.column_stack([places[list(corner)], np.ones(len(corner))]), np.array(list(corner.values())), rcond=None)[0]
    eye = fit[2], fit[2] + fit[0], fit[2] + fit[1]
    log("laid out")

    paired = sum(triangles(o) * (2 if n in ("Ear", "Hand", "Foot", "Eye") else 1) for n, o in parts.items())
    points, faces, uv, _ = locks.mesh(LEVELS[0][3])
    total = paired + sum(len(f) - 2 for f in faces)
    log({n: triangles(o) for n, o in parts.items()}, "total", total)
    if total > LIMIT:
        raise ValueError("%d triangles, more than %d" % (total, LIMIT))
    shadow = new_object("Shadow", points, faces, uv=uv)     # the big locks shade what is under them

    strands = paint_strands()
    under = new_object("FurHigh", surface, surface_faces, under_color(surface), np.zeros((len(surface), 2)))
    points, faces, uv = small.fine_mesh()
    hair = new_object("SmallLocks", points, faces, uv=uv)
    under.data.materials.append(bpy.data.materials.new("a"))
    hair.data.materials.append(bpy.data.materials.new("b"))
    highs = {"Fur": joined([hair, under], "FurHigh")}
    # The first slot has to be the paint.
    order = [m.name[0] for m in highs["Fur"].data.materials]
    if order[0] == "b":
        index = np.empty(len(highs["Fur"].data.polygons), dtype=np.int32)
        highs["Fur"].data.polygons.foreach_get("material_index", index)
        highs["Fur"].data.polygons.foreach_set("material_index", 1 - index)
    highs["Face"] = skin_sculpt("FaceHigh", sh.face, (-0.4, -0.75, 2.05), (0.4, 0.10, 2.95), 0.0055)
    highs["Ear"] = skin_sculpt("EarHigh", sh.ears, (0.30, -0.20, 2.45), (0.50, 0.08, 2.80), 0.006)
    highs["Hand"] = skin_sculpt("HandHigh", sh.hands, (0.90, -0.50, 1.65), (1.95, 0.45, 2.32), 0.009)
    highs["Foot"] = skin_sculpt("FootHigh", sh.feet, (0.10, -0.70, -0.05), (1.10, 0.50, 0.75), 0.009)
    for n in ("Face", "Ear", "Hand", "Foot"):
        highs[n].data.materials.clear()
        highs[n].data.materials.append(bpy.data.materials.new("c"))
    second = other_side(parts["Eye"], "SecondEye", False)
    log("sculpted")

    baked = bake([(parts[n], highs.get(n), 0.055 if n == "Fur" else 0.030) for n in ("Fur", "Face", "Ear", "Hand", "Foot", "Mouth")], strands)
    material = game_material(*finish(baked, strands, eye))
    for o in list(highs.values()) + [shadow, second]:
        bpy.data.objects.remove(o)

    levels = [level(n, parts, locks) for n in range(len(LEVELS))]
    for o in parts.values():
        bpy.data.objects.remove(o)
    skeleton = build_skeleton()
    for obj in levels:
        for attribute in list(obj.data.color_attributes):
            obj.data.color_attributes.remove(attribute)
        obj.data.materials.clear()
        obj.data.materials.append(material)
        obj.data.polygons.foreach_set("material_index", np.zeros(len(obj.data.polygons), dtype=np.int32))
        for e in obj.data.edges:
            e.use_seam = False
        obj.parent = skeleton
        obj.modifiers.new("Armature", "ARMATURE").object = skeleton
        expressions.add_expressions(obj)
    expressions.clean_skin_under_eyes(levels[0])
    # Only the best level shows when the file opens.
    for obj in levels[1:]:
        obj.hide_set(True)
    for image in list(bpy.data.images):
        if not image.name.startswith("BigFoot_"):
            bpy.data.images.remove(image)
    activate(levels[0])
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=path)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=path)
    log("SAVED", path)


main()
