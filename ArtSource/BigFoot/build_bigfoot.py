"""Builds the clay Bigfoot: sculpt, game mesh, baked textures, skeleton and FBX.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/BigFoot/build_bigfoot.py -- [--preview] [--out FOLDER] [--renders FOLDER]

--preview skips the bake and FBX, and only renders the sculpt. Renders go to Temp/BigFoot by default.
After a full build, run Tools > Big Foot > Rebuild Character in Unity.
Proportions were measured from Assets/REFERENCES/clay_bigfoot_ref_front.jpeg, with a height of 3 m.
Blender axes: Z up, Bigfoot faces -Y, his left side is +X.
"""
import math
import os
import sys
import time

import bpy
import numpy as np
import openvdb
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = "--preview" in ARGS
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.abspath(ARGS[ARGS.index("--out") + 1]) if "--out" in ARGS else os.path.join(
    ROOT, "Assets", "Meshes", "Characters", "BigFoot")
RENDERS = os.path.abspath(ARGS[ARGS.index("--renders") + 1]) if "--renders" in ARGS else os.path.join(
    ROOT, "Temp", "BigFoot")
TEXTURE_SIZE = 2048
rng = np.random.default_rng(7)

# Colors are sRGB, sampled from the reference and brightened to undo its shading.
FUR = "854518"
FUR_HEAD = "7E4017"
BELLY = "AC5F26"
SKIN = "DA9869"
EYE = "20120D"
MOUTH = "2A0D07"


# ---------------------------------------------------------------- helpers

START = time.time()


def v(*xyz):
    return np.array(xyz, dtype=np.float64)


def linear(hex_color):
    c = np.array([int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)])
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def normalize(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


LATTICE = rng.random((32, 32, 32)) * 2 - 1


def noise(p, scale):
    """Smooth value noise between -1 and 1."""
    q = p / scale + 100.0
    i = np.floor(q).astype(int)
    f = q - i
    f = f * f * (3 - 2 * f)
    total = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (
                    f[:, 2] if dz else 1 - f[:, 2])
                total = total + w * LATTICE[(i[:, 0] + dx) % 32, (i[:, 1] + dy) % 32, (i[:, 2] + dz) % 32]
    return total


# ---------------------------------------------------------------- distance fields

def ellipsoid(p, c, r):
    q = p - v(*c)
    r = v(*r)
    k0 = np.linalg.norm(q / r, axis=1)
    k1 = np.maximum(np.linalg.norm(q / (r * r), axis=1), 1e-6)
    return k0 * (k0 - 1) / k1


def capsule(p, a, b, ra, rb, extend=0.0):
    a, b = v(*a), v(*b)
    ab = b - a
    h = np.clip((p - a) @ ab / (ab @ ab), 0, 1 + extend)
    return np.linalg.norm(p - a - h[:, None] * ab, axis=1) - (ra + (rb - ra) * np.minimum(h, 1))


def union(k, *ds):
    out = ds[0]
    for d in ds[1:]:
        h = np.clip(0.5 + 0.5 * (d - out) / k, 0, 1)
        out = d * (1 - h) + out * h - k * h * (1 - h)
    return out


def subtract(k, d, cut):
    return -union(k, -d, cut)


def mirrored(p):
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    return q


ARM = ((0.38, 0.04, 2.10), (1.27, 0.04, 2.04), 0.290, 0.215)
LEG = ((0.36, 0.05, 1.08), (0.47, 0.07, 0.34), 0.305, 0.310)


def torso(p):
    return union(0.14,
                 ellipsoid(p, (0, -0.06, 1.37), (0.645, 0.575, 0.615)),
                 ellipsoid(p, (0, 0.05, 1.82), (0.56, 0.45, 0.50)),
                 ellipsoid(p, (0, 0.13, 1.16), (0.50, 0.42, 0.36)))


def arm(p, extend=0.0):
    return capsule(mirrored(p), *ARM, extend=extend)


def leg(p, extend=0.0):
    q = mirrored(p)
    flare = 0.05 * smoothstep(0.62, 0.30, q[:, 2])
    return capsule(q, *LEG, extend=extend) - flare


def body(p):
    q = mirrored(p)
    arms = np.maximum(arm(p), q[:, 0] - 1.29)
    legs = np.maximum(leg(p), 0.30 - q[:, 2])
    return union(0.018, union(0.09, torso(p), arms), legs)


def face_outline(p):
    """Distance in the XZ plane to the hairless part of the face; negative inside."""
    q = np.column_stack([p[:, 0], np.zeros(len(p)), p[:, 2]])
    return union(0.05,
                 ellipsoid(q, (0, 0, 2.595), (0.190, 1, 0.225)),
                 ellipsoid(q, (0, 0, 2.335), (0.285, 1, 0.170)))


def hair_shell(p):
    return union(0.16,
                 ellipsoid(p, (0, 0.05, 2.74), (0.235, 0.285, 0.265)),
                 ellipsoid(p, (0, 0.03, 2.56), (0.345, 0.385, 0.33)),
                 ellipsoid(p, (0, 0.04, 2.30), (0.430, 0.420, 0.30)),
                 ellipsoid(p, (0, -0.20, 2.17), (0.31, 0.22, 0.15)))


def hair(p):
    hole = np.maximum(face_outline(p), p[:, 1] + 0.22)
    return subtract(0.02, hair_shell(p), hole)


def mouth_cut(p):
    t = p[:, 0] / 0.225
    top = 2.348 + 0.022 * t ** 2
    bottom = 2.308 + 0.062 * np.abs(t) ** 2.4
    middle, half = (top + bottom) / 2, (top - bottom) / 2
    d = np.abs(p[:, 2] - middle) - half
    return np.maximum(np.maximum(d, np.abs(p[:, 0]) - 0.225), p[:, 1] + 0.45)


def face(p):
    q = mirrored(p)
    d = union(0.05,
              ellipsoid(p, (0, -0.215, 2.590), (0.235, 0.170, 0.262)),
              ellipsoid(p, (0, -0.375, 2.330), (0.300, 0.245, 0.172)))
    d = union(0.035, d, ellipsoid(q, (0.054, -0.435, 2.535), (0.078, 0.100, 0.062)))
    d = subtract(0.012, d, ellipsoid(q, (0.052, -0.538, 2.540), (0.021, 0.045, 0.019)))
    # Shallow sockets keep the eyes sitting in the clay instead of on it.
    d = subtract(0.02, d, ellipsoid(q, (0.076, -0.425, 2.662), (0.040, 0.04, 0.042)))
    return subtract(0.012, d, mouth_cut(p))


def ears(p):
    q = mirrored(p)
    d = ellipsoid(q, (0.338, -0.065, 2.620), (0.045, 0.075, 0.100))
    return subtract(0.02, d, ellipsoid(q, (0.388, -0.090, 2.620), (0.026, 0.038, 0.056)))


FINGERS = [  # side offset, radius, length
    (-0.185, 0.088, 1.00),
    (-0.045, 0.092, 1.06),
    (0.095, 0.088, 1.00),
    (0.220, 0.076, 0.84),
]


def finger_points(i):
    y, r, length = FINGERS[i]
    y += 0.03
    return [v(1.50, y * 0.92, 2.055), v(1.50 + 0.165 * length, y, 2.020), v(1.50 + 0.225 * length, y, 1.880)]


THUMB = [v(1.34, -0.165, 2.00), v(1.43, -0.285, 1.935), v(1.475, -0.315, 1.815)]


def hands(p):
    q = mirrored(p)
    d = union(0.06,
              ellipsoid(q, (1.42, 0.035, 2.045), (0.20, 0.255, 0.150)),
              capsule(q, (1.15, 0.04, 2.055), (1.36, 0.04, 2.05), 0.15, 0.16))
    for i in range(4):
        a, b, c = finger_points(i)
        r = FINGERS[i][1]
        d = union(0.030, d, union(0.03, capsule(q, a, b, r, r), capsule(q, b, c, r, r * 0.92)))
    a, b, c = THUMB
    return union(0.035, d, union(0.03, capsule(q, a, b, 0.095, 0.088), capsule(q, b, c, 0.088, 0.082)))


TOES = [  # x, y, radius
    (0.385, -0.430, 0.155),
    (0.595, -0.470, 0.128),
    (0.745, -0.425, 0.116),
    (0.855, -0.350, 0.098),
    (0.940, -0.250, 0.086),
]


def feet(p):
    q = mirrored(p)
    d = union(0.08,
              ellipsoid(q, (0.60, -0.03, 0.10), (0.350, 0.44, 0.285)),
              ellipsoid(q, (0.53, 0.15, 0.13), (0.25, 0.25, 0.25)),
              capsule(q, (0.47, 0.07, 0.45), (0.50, 0.05, 0.20), 0.22, 0.25))
    for x, y, r in TOES:
        d = union(0.030, d, capsule(q, (x * 0.93 + 0.03, y + 0.2, r * 1.05), (x, y, r * 0.98), r * 0.95, r))
    return union(0.02, np.maximum(d, -p[:, 2]), np.maximum(d, -p[:, 2]) + 0.02)


def gradient(field, p, e=0.004):
    g = np.empty_like(p)
    for axis in range(3):
        o = np.zeros(3)
        o[axis] = e
        g[:, axis] = field(p + o) - field(p - o)
    return normalize(g)


def project(field, p, steps=3):
    for _ in range(steps):
        p = p - field(p)[:, None] * gradient(field, p)
    return p


# ---------------------------------------------------------------- sculpting

def extract(field, low, high, voxel):
    low, high = v(*low), v(*high)
    n = np.ceil((high - low) / voxel).astype(int) + 1
    axes = [low[i] + np.arange(n[i]) * voxel for i in range(3)]
    values = np.empty(n, dtype=np.float32)
    yy, zz = np.meshgrid(axes[1], axes[2], indexing="ij")
    for i, x in enumerate(axes[0]):
        p = np.column_stack([np.full(yy.size, x), yy.ravel(), zz.ravel()])
        values[i] = field(p).reshape(yy.shape)
    grid = openvdb.FloatGrid(1.0)
    grid.copyFromArray(values)
    points, quads = grid.convertToQuads(isovalue=0.0)
    points = points.astype(np.float64) * voxel + low
    points = points - field(points)[:, None] * gradient(field, points)
    quads = quads.astype(int)
    a, b, c = (points[quads[:, i]] for i in range(3))
    outward = np.einsum("ij,ij->i", np.cross(b - a, c - a), gradient(field, a))
    if outward.sum() < 0:
        quads = quads[:, ::-1]
    return points, quads


def scatter(points, spacing, candidates=60000):
    """Evenly spaced random subset of points. spacing: one distance per point."""
    order = rng.permutation(len(points))[:candidates]
    cell = float(spacing.max())
    taken, buckets = [], {}
    for i in order:
        p, s = points[i], spacing[i]
        key = tuple(np.floor(p / cell).astype(int))
        near = (j for dx in (-1, 0, 1) for dy in (-1, 0, 1) for dz in (-1, 0, 1)
                for j in buckets.get((key[0] + dx, key[1] + dy, key[2] + dz), ()))
        if all(np.sum((points[j] - p) ** 2) > min(s, spacing[j]) ** 2 for j in near):
            taken.append(i)
            buckets.setdefault(key, []).append(i)
    return points[np.array(taken)]


RINGS, SEGMENTS = 6, 18


def flake_template():
    """Rounded clay petal: x along its length (tip at +1), y across, z height."""
    verts, faces = [(0.0, 0.0, 1.0)], []
    for r in range(1, RINGS + 1):
        f = r / RINGS
        for s in range(SEGMENTS):
            a = 2 * math.pi * s / SEGMENTS
            x, y = math.cos(a) * f, math.sin(a) * f
            y *= 1.0 - 0.28 * max(x, 0) ** 2 - 0.10 * max(-x, 0)
            verts.append((x, y, (1 - f ** 5) if r < RINGS else -0.6))
    for s in range(SEGMENTS):
        faces.append((0, 1 + s, 1 + (s + 1) % SEGMENTS))
    for r in range(RINGS - 1):
        for s in range(SEGMENTS):
            a, b = 1 + r * SEGMENTS + s, 1 + r * SEGMENTS + (s + 1) % SEGMENTS
            faces.append((a, a + SEGMENTS, b + SEGMENTS, b))
    # A closed underside, or remeshing tears holes where petals hang free.
    verts.append((0.0, 0.0, -0.6))
    rim = 1 + (RINGS - 1) * SEGMENTS
    for s in range(SEGMENTS):
        faces.append((len(verts) - 1, rim + (s + 1) % SEGMENTS, rim + s))
    return np.array(verts), faces


TEMPLATE, TEMPLATE_FACES = flake_template()


def make_flakes(field, centers, flow, length, width, height, lift):
    """Lays one petal per center on the surface, each following the flow direction."""
    centers = project(field, centers)
    n = gradient(field, centers)
    d = flow - np.einsum("ij,ij->i", flow, n)[:, None] * n
    d = normalize(d)
    side = np.cross(n, d)
    turn = rng.normal(0, 0.34, len(centers))[:, None]
    d, side = d * np.cos(turn) + side * np.sin(turn), side * np.cos(turn) - d * np.sin(turn)
    size = rng.uniform(0.75, 1.42, (len(centers), 1))
    t = TEMPLATE
    count = len(centers)
    along = (t[None, :, 0] * length[:, None] * size)[..., None]
    across = (t[None, :, 1] * width[:, None] * size * rng.uniform(0.88, 1.12, (count, 1)))[..., None]
    flat = centers[:, None] + d[:, None] * along + side[:, None] * across
    flat = project(field, flat.reshape(-1, 3), 2)
    normals = gradient(field, flat)
    lift = lift * rng.uniform(0.5, 1.7, len(lift))
    raised = t[None, :, 2] * height[:, None] + lift[:, None] * np.clip(t[None, :, 0] * 0.5 + 0.5, 0, 1) - 0.25 * lift[:, None]
    points = flat + normals * raised.reshape(-1, 1)
    points += normals * (noise(points, 0.040) * 0.0060 + noise(points, 0.10) * 0.0060)[:, None]
    faces = [tuple(i + k * len(t) for i in f) for k in range(count) for f in TEMPLATE_FACES]
    tint = np.repeat(rng.normal(0, 1, count), len(t))
    # The root of each petal is darker, like pressed clay.
    shade = np.tile(0.90 + 0.12 * np.clip(t[:, 0] * 0.5 + 0.5, 0, 1), count)
    return points, faces, tint, shade


def new_object(name, points, faces, color=None, gloss=None):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points.tolist(), [], [tuple(int(i) for i in f) for f in faces])
    mesh.polygons.foreach_set("use_smooth", np.ones(len(mesh.polygons), dtype=bool))
    if color is not None:
        layer = mesh.color_attributes.new("Clay", "FLOAT_COLOR", "POINT")
        rgba = np.column_stack([np.clip(color, 0, 1), gloss if gloss is not None else np.full(len(points), 0.3)])
        layer.data.foreach_set("color", rgba.astype(np.float32).ravel())
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def belly_mask(p):
    d = np.sqrt((p[:, 0] / 0.60) ** 2 + ((p[:, 2] - 1.50) / 0.72) ** 2)
    return smoothstep(1.05, 0.35, d) * smoothstep(0.05, -0.30, p[:, 1])


def fur_color(p, base):
    mask = belly_mask(p)[:, None]
    return linear(base) * (1 - mask) + linear(BELLY) * mask


def dented(field, points, amount):
    return points + gradient(field, points) * (
        noise(points, 0.13) * amount + noise(points, 0.05) * amount * 0.45)[:, None]


def merge(groups):
    points, faces, colors, offset = [], [], [], 0
    for p, f, c in groups:
        points.append(p)
        colors.append(c)
        faces += [tuple(int(i) + offset for i in q) for q in f]
        offset += len(p)
    return np.vstack(points), faces, np.vstack(colors)


def flake_group(field, centers, flow, length, width, height, lift, base):
    points, faces, tint, shade = make_flakes(field, centers, flow, length, width, height, lift)
    return points, faces, fur_color(points, base) * (shade * (1 + 0.070 * tint * (1 - 0.6 * belly_mask(points))))[:, None]


def ring(count, jitter=0.25):
    return (np.arange(count) + rng.uniform(-jitter, jitter, count)) * 2 * math.pi / count


def sculpt_body():
    points, faces = extract(body, (-1.45, -0.78, 0.2), (1.45, 0.78, 2.5), 0.014)
    groups = [(dented(body, points, 0.014), faces, fur_color(points, FUR) * 0.92)]
    belly = belly_mask(points)
    centers = scatter(points, 0.073 + 0.010 * belly)
    q = np.abs(centers[:, 0])
    keep = (q < 1.20) & (centers[:, 2] > 0.36)
    centers = centers[keep]
    q = np.abs(centers[:, 0])
    on_arm = smoothstep(0.45, 0.62, q)[:, None] * (centers[:, 2] > 1.7)[:, None]
    along_arm = np.column_stack([np.sign(centers[:, 0]), np.zeros(len(q)), np.full(len(q), -0.35)])
    flow = v(0, 0, -1) * (1 - on_arm) + along_arm * on_arm
    b = belly_mask(centers)
    # The belly is almost smooth in the reference: pressed clay instead of petals.
    groups.append(flake_group(body, centers, flow, 0.090 + 0.004 * b, 0.062 + 0.012 * b,
                              0.020 - 0.015 * b, 0.028 - 0.0255 * b, FUR))
    # Chest petals under the beard.
    chest = np.array([(x, -0.4, z) for x, z in
                      [(-0.01, 1.86), (0.13, 1.88), (-0.13, 1.90), (0.06, 1.77), (-0.06, 1.76), (0.20, 1.80),
                       (0.0, 1.66), (0.27, 1.90), (-0.25, 1.88)]])
    m = len(chest)
    groups.append(flake_group(torso, chest, np.tile(v(0, 0, -1), (m, 1)), np.full(m, 0.080), np.full(m, 0.062),
                              np.full(m, 0.016), np.full(m, 0.012), FUR))
    # Ragged cuffs that hang over the hands and feet.
    for side in (-1, 1):
        for x, n, long in ((1.215, 15, 0.105), (1.13, 14, 0.10)):
            a = ring(n)
            c = np.column_stack([np.full(n, side * x), 0.04 + 0.22 * np.cos(a), 2.055 + 0.22 * np.sin(a)])
            groups.append(flake_group(lambda p: arm(p, 0.6), c, np.tile(v(side, 0, 0), (n, 1)),
                                      rng.uniform(0.9, 1.25, n) * long, np.full(n, 0.068),
                                      np.full(n, 0.024), np.full(n, 0.030), FUR))
        for z, n, long in ((0.345, 19, 0.105), (0.43, 18, 0.10)):
            a = ring(n)
            c = np.column_stack([side * (0.47 + 0.37 * np.cos(a)), 0.07 + 0.37 * np.sin(a), np.full(n, z)])
            groups.append(flake_group(lambda p: leg(p, 0.6), c, np.tile(v(0, 0, -1), (n, 1)),
                                      rng.uniform(0.9, 1.25, n) * long, np.full(n, 0.078),
                                      np.full(n, 0.026), np.full(n, 0.032), FUR))
    return merge(groups)


def sculpt_hair():
    points, faces = extract(hair, (-0.62, -0.62, 1.9), (0.62, 0.62, 3.1), 0.012)
    groups = [(dented(hair, points, 0.008), faces, np.tile(linear(FUR_HEAD) * 0.85, (len(points), 1)))]
    shell, _ = extract(hair_shell, (-0.62, -0.62, 1.9), (0.62, 0.62, 3.1), 0.014)
    centers = scatter(shell, np.full(len(shell), 0.066))
    in_front = centers[:, 1] < -0.05
    outline = face_outline(centers)
    keep = (centers[:, 2] > 2.08) & ~(in_front & (outline < 0.055))
    centers = centers[keep]

    def flow_for(c):
        away = np.column_stack([c[:, 0] * 0.9, (c[:, 1] - 0.05) * 0.5, np.zeros(len(c))])
        return away * smoothstep(2.6, 2.95, c[:, 2])[:, None] * 2 + v(0, 0, -1)

    n = len(centers)
    groups.append(flake_group(hair_shell, centers, flow_for(centers), np.full(n, 0.105), np.full(n, 0.060),
                              np.full(n, 0.024), np.full(n, 0.026), FUR_HEAD))
    # One neat row of petals frames the face.
    rim = []
    for a in np.linspace(0, 2 * math.pi, 30, endpoint=False):
        direction = v(math.sin(a), 0, math.cos(a))
        lo, hi = 0.0, 0.6
        for _ in range(30):
            mid = (lo + hi) / 2
            inside = face_outline((v(0, 0, 2.46) + direction * mid)[None])[0] < 0.040
            lo, hi = (mid, hi) if inside else (lo, mid)
        rim.append(v(0, -0.5, 2.46) + direction * lo)
    rim = np.array(rim)
    n = len(rim)
    tangent = np.column_stack([np.sign(rim[:, 0]) * 0.35, np.zeros(n), np.full(n, -1.0)])
    top = rim[:, 2] > 2.78
    tangent[top] = np.column_stack([np.sign(rim[top, 0]) * 1.0, np.zeros(top.sum()), np.full(top.sum(), -0.5)])
    # Aim at the surface straight behind each rim point.
    for _ in range(40):
        rim[:, 1] += np.maximum(hair_shell(rim), 0) * 0.8
    groups.append(flake_group(hair_shell, rim, tangent, np.full(n, 0.088), np.full(n, 0.050),
                              np.full(n, 0.028), np.full(n, 0.020), FUR_HEAD))
    # Beard tips hang free below the chin.
    for z, count, reach in ((2.10, 13, 1.15), (2.16, 14, 1.25)):
        a = np.linspace(-1.35, 1.35, count) * reach + rng.uniform(-0.04, 0.04, count)
        c = np.column_stack([0.36 * np.sin(a), -0.05 - 0.36 * np.cos(a), np.full(count, z)])
        hang = lambda p: hair_shell(np.column_stack([p[:, 0], p[:, 1], np.maximum(p[:, 2], 2.15)]))
        groups.append(flake_group(hang, c, np.tile(v(0, 0, -1), (count, 1)), rng.uniform(0.09, 0.12, count),
                                  np.full(count, 0.060), np.full(count, 0.026), np.full(count, 0.020), FUR_HEAD))
    return merge(groups)


def sculpt_skin(field, low, high, voxel, dents):
    points, faces = extract(field, low, high, voxel)
    points = dented(field, points, dents)
    tone = 1 + 0.05 * noise(points, 0.16)[:, None]
    return points, faces, np.tile(linear(SKIN), (len(points), 1)) * tone


def sculpt_face():
    points, faces, colors = sculpt_skin(face, (-0.4, -0.75, 2.05), (0.4, 0.05, 2.95), 0.007, 0.0065)
    inside_mouth = smoothstep(0.004, -0.004, mouth_cut(points) - 0.006) * (points[:, 1] > -0.60)
    depth = smoothstep(-0.63, -0.56, points[:, 1])
    m = (inside_mouth * depth)[:, None]
    nostril = smoothstep(0.012, 0.0, ellipsoid(mirrored(points), (0.052, -0.538, 2.540), (0.021, 0.045, 0.019)))[:, None]
    colors = colors * (1 - m) + linear(MOUTH) * m
    return points, faces, colors * (1 - 0.72 * nostril)


def sculpt_eyes():
    groups = []
    for side in (-1, 1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=20, radius=1)
        o = bpy.context.object
        unit = np.array([x.co[:] for x in o.data.vertices])
        faces = [tuple(f.vertices) for f in o.data.polygons]
        bpy.data.objects.remove(o)
        y = -0.5
        for _ in range(60):
            y += max(face(v(side * 0.076, y, 2.662)[None])[0], 0) * 0.8
        points = unit * v(0.031, 0.028, 0.033) + v(side * 0.076, y - 0.004, 2.662)
        groups.append((points, faces, np.tile(linear(EYE), (len(points), 1))))
    return merge(groups)


# ---------------------------------------------------------------- game mesh

def activate(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[-1]


def apply_modifiers(obj):
    activate(obj)
    for m in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def game_part(high, voxel, target, remesh=True):
    low = high.copy()
    low.data = high.data.copy()
    low.name = high.name.replace("High", "Low")
    bpy.context.scene.collection.objects.link(low)
    if remesh:
        m = low.modifiers.new("Remesh", "REMESH")
        m.mode = "VOXEL"
        m.voxel_size = voxel
        m = low.modifiers.new("Smooth", "SMOOTH")
        m.factor, m.iterations = 0.5, 1
        apply_modifiers(low)
    m = low.modifiers.new("Decimate", "DECIMATE")
    m.ratio = min(1.0, target / triangles(low))
    apply_modifiers(low)
    low.data.polygons.foreach_set("use_smooth", np.ones(len(low.data.polygons), dtype=bool))
    return low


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
    for _f, _pts in [("Thumb", THUMB)] + [(f, finger_points(i)) for i, f in
                                          enumerate(("Index", "Middle", "Ring", "Pinky"))]:
        BONES.append((_n + "Hand" + _f + "1", _n + "Hand", _m(_pts[0]), _m(_pts[1])))
        BONES.append((_n + "Hand" + _f + "2", _n + "Hand" + _f + "1", _m(_pts[1]), _m(_pts[2])))
PREFIX = "mixamorig:"


def build_skeleton():
    data = bpy.data.armatures.new("BigFootSkeleton")
    obj = bpy.data.objects.new("BigFootSkeleton", data)
    bpy.context.scene.collection.objects.link(obj)
    activate(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, head, tail in BONES:
        b = data.edit_bones.new(PREFIX + name)
        b.head, b.tail = head, tail
        if parent:
            b.parent = data.edit_bones[PREFIX + parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def coordinates(obj):
    a = np.empty(len(obj.data.vertices) * 3)
    obj.data.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def assign(obj, weights):
    names = list(weights)
    w = np.column_stack([np.broadcast_to(weights[n], len(obj.data.vertices)) for n in names]).astype(float)
    # Unity uses up to four bones per vertex.
    if w.shape[1] > 4:
        cut = np.sort(w, axis=1)[:, -4][:, None]
        w = np.where(w >= cut, w, 0)
    w /= np.maximum(w.sum(axis=1, keepdims=True), 1e-9)
    for k, n in enumerate(names):
        group = obj.vertex_groups.new(name=PREFIX + n)
        for i in np.nonzero(w[:, k] > 0.004)[0]:
            group.add([int(i)], float(w[i, k]), "REPLACE")


def weigh_body(obj):
    p = coordinates(obj)
    q, z = np.abs(p[:, 0]), p[:, 2]
    arm_amount = smoothstep(0.34, 0.66, q) * smoothstep(1.62, 1.86, z)
    shoulder = smoothstep(0.16, 0.42, q) * smoothstep(1.70, 2.02, z) * (1 - arm_amount) * 0.7
    leg_amount = smoothstep(-0.07, 0.15, torso(p) - leg(p)) * smoothstep(1.28, 0.86, z)
    leg_amount = np.maximum(leg_amount, smoothstep(0.86, 0.72, z))
    forearm = smoothstep(0.68, 1.00, q)
    shin = smoothstep(0.84, 0.52, z)
    rest = np.clip(1 - arm_amount - shoulder - leg_amount, 0, 1)
    chain = [("Hips", 1.20), ("Spine", 1.42), ("Spine1", 1.68), ("Spine2", 1.95)]
    heights = np.array([h for _, h in chain])
    weights = {}
    for k, (n, _) in enumerate(chain):
        weights[n] = rest * np.interp(z, heights, np.eye(4)[k])
    for side, name in ((1, "Left"), (-1, "Right")):
        mine = p[:, 0] * side > 0
        weights[name + "Shoulder"] = shoulder * mine
        weights[name + "Arm"] = arm_amount * (1 - forearm) * mine
        weights[name + "ForeArm"] = arm_amount * forearm * mine
        weights[name + "UpLeg"] = leg_amount * (1 - shin) * mine
        weights[name + "Leg"] = leg_amount * shin * mine
    assign(obj, weights)


def weigh_hands(obj):
    p = coordinates(obj)
    q = mirrored(p)
    chains = [("Thumb", THUMB, 0.09)] + [(n, finger_points(i), FINGERS[i][1]) for i, n in
                                         enumerate(("Index", "Middle", "Ring", "Pinky"))]
    distance = np.column_stack([np.minimum(capsule(q, c[0], c[1], r, r), capsule(q, c[1], c[2], r, r))
                                for _, c, r in chains])
    nearest = distance.argmin(axis=1)
    weights = {side + "Hand": np.zeros(len(p)) for side in ("Left", "Right")}
    for k, (name, c, r) in enumerate(chains):
        first = c[1] - c[0]
        t = (q - c[0]) @ first / (first @ first)
        finger = (nearest == k) * smoothstep(-0.05, 0.55, t)
        second = c[2] - c[1]
        bend = smoothstep(-0.35, 0.35, (q - c[1]) @ normalize(normalize(first) + normalize(second)) / r)
        for side, s in (("Left", 1), ("Right", -1)):
            mine = p[:, 0] * s > 0
            weights[side + "Hand" + name + "1"] = finger * (1 - bend) * mine
            weights[side + "Hand" + name + "2"] = finger * bend * mine
            weights[side + "Hand"] += (nearest == k) * (1 - smoothstep(-0.05, 0.55, t)) * mine
    assign(obj, weights)


def weigh_feet(obj):
    p = coordinates(obj)
    toe = smoothstep(-0.20, -0.38, p[:, 1])
    assign(obj, {side + bone: amount * (p[:, 0] * s > 0) for side, s in (("Left", 1), ("Right", -1))
                 for bone, amount in (("Foot", 1 - toe), ("ToeBase", toe))})


# ---------------------------------------------------------------- materials, bake, render

def clay_material(name, emission):
    """Clay for previews, or its flat color for the bake."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    attribute = nodes.new("ShaderNodeAttribute")
    attribute.attribute_name = "Clay"
    if emission:
        shader = nodes.new("ShaderNodeEmission")
        links.new(attribute.outputs["Color"], shader.inputs["Color"])
        links.new(shader.outputs[0], out.inputs["Surface"])
        return mat
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    links.new(attribute.outputs["Color"], shader.inputs["Base Color"])
    shader.inputs["Roughness"].default_value = 0.62
    coords = nodes.new("ShaderNodeTexCoord")
    previous = None
    for scale, strength, distance in ((14, 0.35, 0.010), (70, 0.25, 0.003)):
        tex = nodes.new("ShaderNodeTexNoise")
        tex.inputs["Scale"].default_value = scale
        tex.inputs["Detail"].default_value = 3
        links.new(coords.outputs["Object"], tex.inputs["Vector"])
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = strength
        bump.inputs["Distance"].default_value = distance
        links.new(tex.outputs[0], bump.inputs["Height"])
        if previous:
            links.new(previous.outputs[0], bump.inputs["Normal"])
        previous = bump
    links.new(previous.outputs[0], shader.inputs["Normal"])
    links.new(shader.outputs[0], out.inputs["Surface"])
    return mat


def set_material(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)


def studio(scene):
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 20
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("Studio")
    scene.world = world
    world.use_nodes = True
    background = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs[0].default_value = (0.62, 0.64, 0.66, 1)
    background.inputs[1].default_value = 0.45
    for name, position, energy, size in (("Key", (-3.5, -5, 5.5), 420, 3), ("Fill", (4.5, -4, 2.5), 70, 4)):
        light = bpy.data.lights.new(name, "AREA")
        light.energy, light.size = energy, size
        o = bpy.data.objects.new(name, light)
        o.location = position
        o.rotation_euler = (Vector((0, 0, 1.4)) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(o)
    bpy.ops.mesh.primitive_plane_add(size=60)
    floor = bpy.context.object
    floor.name = "StudioFloor"
    mat = bpy.data.materials.new("StudioFloor")
    mat.use_nodes = True
    next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (
        0.55, 0.56, 0.57, 1)
    set_material(floor, mat)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    return camera


def render(camera, name, eye, target=(0, 0, 1.45), lens=70, size=(640, 640)):
    scene = bpy.context.scene
    camera.data.lens = lens
    camera.location = eye
    camera.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = os.path.join(RENDERS, name + ".png")
    bpy.ops.render.render(write_still=True)


def render_views(camera, prefix):
    render(camera, prefix + "_front", (0, -8.2, 1.7))
    render(camera, prefix + "_face", (0.5, -3.0, 2.6), (0, -0.2, 2.45), 70)


def bake(scene, pairs, game):
    clay, flat = clay_material("BakeClay", False), clay_material("BakeColor", True)
    target = bpy.data.materials.new("BigFoot")
    target.use_nodes = True
    set_material(game, target)
    node = target.node_tree.nodes.new("ShaderNodeTexImage")
    target.node_tree.nodes.active = node
    images = {}
    settings = scene.render.bake
    settings.use_selected_to_active = True
    settings.use_clear = False
    settings.normal_g = "POS_Y"
    # Each part of the game mesh only sees its own sculpt, so cuffs never bleed onto hands.
    parts = {}
    for low, high in pairs:
        copy = low.copy()
        copy.data = low.data.copy()
        set_material(copy, target)
        scene.collection.objects.link(copy)
        parts[high.name] = copy
    game.hide_render = True
    for low, _ in pairs:
        low.hide_render = True
    for kind, material, samples in (("EMIT", flat, 1), ("NORMAL", clay, 4), ("AO", clay, 24)):
        image = bpy.data.images.new("Bake" + kind, TEXTURE_SIZE, TEXTURE_SIZE, float_buffer=True,
                                    is_data=kind != "EMIT")
        image.generated_color = (0, 0, 0, 0)
        node.image = images[kind] = image
        scene.cycles.samples = samples
        for _, high in pairs:
            set_material(high, material)
        for low, high in pairs:
            copy = parts[high.name]
            for other in parts.values():
                other.hide_render = other is not copy
            activate(high, copy)
            distance = 0.05 if "Eyes" not in high.name else 0.01
            bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=distance,
                                max_ray_distance=distance * 2.5, use_clear=False, margin=0)
        print(f"{time.time() - START:.0f}s BAKED", kind)
    for copy in parts.values():
        bpy.data.objects.remove(copy)
    return images


def pixels(image):
    a = np.empty(image.size[0] * image.size[1] * 4, dtype=np.float32)
    image.pixels.foreach_get(a)
    return a.reshape(-1, 4)


def filled(image, background):
    """Extends the baked islands into the empty texels, without touching any other island."""
    a = pixels(image).reshape(TEXTURE_SIZE, TEXTURE_SIZE, 4)
    color, covered = a[..., :3] * (a[..., 3:] > 0.5), (a[..., 3] > 0.5).astype(np.float32)
    for _ in range(16):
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
    return color.reshape(-1, 3)


def save_png(name, rgba, data):
    image = bpy.data.images.new(name, TEXTURE_SIZE, TEXTURE_SIZE, alpha=True, is_data=data)
    image.alpha_mode = "CHANNEL_PACKED"
    image.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(OUT, name + ".png")
    image.file_format = "PNG"
    image.save()
    return image


def save_textures(images):
    color, ao = filled(images["EMIT"], (0.2, 0.08, 0.03)), filled(images["AO"], 1)[:, :1]
    # The alpha channel holds smoothness: shiny eyes, matte clay.
    eyes = np.abs(color - linear(EYE)).max(axis=1, keepdims=True) < 0.0015
    smoothness = np.where(eyes, 0.80, 0.34)
    # Some of the crevice shading goes into the color, so it survives on Low quality without SSAO.
    color = color * (0.42 + 0.58 * np.clip(ao, 0, 1) ** 1.1)
    srgb = np.where(color <= 0.0031308, color * 12.92, 1.055 * np.maximum(color, 1e-8) ** (1 / 2.4) - 0.055)
    base = save_png("BigFoot_BaseColor", np.hstack([srgb, smoothness]), False)
    normal = np.hstack([filled(images["NORMAL"], (0.5, 0.5, 1)), np.ones((TEXTURE_SIZE ** 2, 1))])
    return base, save_png("BigFoot_Normal", normal, True)


def game_material(mat, base, normal):
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    color = nodes.new("ShaderNodeTexImage")
    color.image = base
    bump = nodes.new("ShaderNodeTexImage")
    bump.image = normal
    convert = nodes.new("ShaderNodeNormalMap")
    invert = nodes.new("ShaderNodeMath")
    invert.operation = "SUBTRACT"
    invert.inputs[0].default_value = 1
    links.new(color.outputs["Color"], shader.inputs["Base Color"])
    links.new(color.outputs["Alpha"], invert.inputs[1])
    links.new(invert.outputs[0], shader.inputs["Roughness"])
    links.new(bump.outputs["Color"], convert.inputs["Color"])
    links.new(convert.outputs[0], shader.inputs["Normal"])
    links.new(shader.outputs[0], out.inputs["Surface"])


# ---------------------------------------------------------------- main

def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(RENDERS, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    highs = {}
    for name, sculpted in (
            ("Body", sculpt_body()),
            ("Hair", sculpt_hair()),
            ("Face", sculpt_face()),
            ("Ears", sculpt_skin(ears, (-0.48, -0.25, 2.45), (0.48, 0.10, 2.80), 0.008, 0.002)),
            ("Hands", sculpt_skin(hands, (-1.95, -0.50, 1.65), (1.95, 0.45, 2.32), 0.010, 0.008)),
            ("Feet", sculpt_skin(feet, (-1.10, -0.70, -0.05), (1.10, 0.50, 0.75), 0.010, 0.007)),
            ("Eyes", sculpt_eyes())):
        highs[name] = new_object(name + "High", *sculpted)
        print(f"{time.time() - START:.0f}s SCULPTED", name, len(highs[name].data.vertices))

    camera = studio(scene)
    if PREVIEW:
        clay = clay_material("Clay", False)
        for o in highs.values():
            set_material(o, clay)
        render_views(camera, "sculpt")
        return

    budget = {"Body": (0.014, 13500), "Hair": (0.011, 7500), "Face": (0.008, 3000), "Ears": (0.010, 320),
              "Hands": (0.011, 3600), "Feet": (0.012, 2400), "Eyes": (0, 260)}
    lows = {n: game_part(o, *budget[n], remesh=n != "Eyes") for n, o in highs.items()}
    weigh_body(lows["Body"])
    weigh_hands(lows["Hands"])
    weigh_feet(lows["Feet"])
    for n in ("Hair", "Face", "Ears", "Eyes"):
        assign(lows[n], {"Head": 1.0})

    # Unwrap everything together so the parts share one texture.
    # The bumps are smoothed out while unwrapping: they would shatter it into thousands of islands.
    shapes = {o: coordinates(o) for o in lows.values()}
    activate(*lows.values())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.vertices_smooth(factor=0.5, repeat=25)
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.002, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for o, shape in shapes.items():
        o.data.vertices.foreach_set("co", shape.ravel())
        o.data.update()
    copies = []
    for o in lows.values():
        c = o.copy()
        c.data = o.data.copy()
        scene.collection.objects.link(c)
        copies.append(c)
    activate(*copies)
    bpy.ops.object.join()
    game = bpy.context.object
    game.name = game.data.name = "BigFoot"
    for attribute in list(game.data.color_attributes):
        game.data.color_attributes.remove(attribute)
    print("GAME MESH", triangles(game), "triangles,", len(game.data.vertices), "vertices")

    images = bake(scene, [(lows[n], highs[n]) for n in lows], game)
    base, normal = save_textures(images)
    game.hide_render = False
    set_material(game, bpy.data.materials["BigFoot"])
    game_material(bpy.data.materials["BigFoot"], base, normal)
    for o in list(highs.values()) + list(lows.values()):
        bpy.data.objects.remove(o)

    skeleton = build_skeleton()
    game.parent = skeleton
    game.modifiers.new("Armature", "ARMATURE").object = skeleton
    scene.cycles.samples = 20
    render_views(camera, "game")

    activate(game, skeleton)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, "BigFoot.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False, bake_anim=False, mesh_smooth_type="OFF",
        use_tspace=False, path_mode="STRIP")
    print("EXPORTED", OUT)


main()
