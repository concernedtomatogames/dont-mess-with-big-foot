"""The shape of Bigfoot as distance functions: negative inside, positive outside, in meters.

Proportions were measured from Assets/REFERENCES/clay_bigfoot_ref_front.jpeg, with a height of 3 m.
Blender axes: Z up, Bigfoot faces -Y, his left side is +X.
"""
import functools

import numpy as np
import openvdb
from mathutils.kdtree import KDTree

rng = np.random.default_rng(7)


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
                 ellipsoid(q, (0, 0, 2.560), (0.196, 1, 0.232)),
                 ellipsoid(q, (0, 0, 2.490), (0.215, 1, 0.130)),
                 ellipsoid(q, (0, 0, 2.350), (0.285, 1, 0.165)))


def hair_shell(p):
    return union(0.16,
                 ellipsoid(p, (0, 0.05, 2.74), (0.235, 0.285, 0.265)),
                 ellipsoid(p, (0, 0.00, 2.57), (0.345, 0.415, 0.33)),
                 ellipsoid(p, (0, 0.04, 2.30), (0.430, 0.420, 0.30)),
                 ellipsoid(p, (0, -0.20, 2.17), (0.31, 0.22, 0.15)))


def fur(p):
    """Everything that has fur, as one surface: body, arms, legs and head. The face sits in a shallow hollow."""
    d = union(0.05, body(p), hair_shell(p))
    return subtract(0.02, d, np.maximum(face_outline(p) - 0.004, p[:, 1] + 0.23))


# ---------------------------------------------------------------- skin

# Measured in the reference: the visible disc is 0.39 of the distance between the eyes, and in profile it is almost flush
# with the skin. So each eye is a slice of a bigger ball: a perfect circle that rises EYE_RISE out of a flat face. Its edge
# is EYE_EDGE above the skin, so the few polygons of the skin can't cut into the circle.
EYE_AT, EYE_RADIUS, EYE_RISE, EYE_EDGE = (0.080, 2.657), 0.032, 0.010, 0.003


def mouth(t):
    """Upper and lower edge of the smile, for t from -1 (his right corner) to 1."""
    return 2.352 + 0.020 * t ** 2, 2.300 + 0.072 * np.abs(t) ** 2.4


MOUTH_HALF = 0.225


def nose(p):
    """One broad pad below the eyes, with a low wing on each side. It has no bridge: between the eyes the face is flat."""
    return union(0.050,
                 ellipsoid(p, (0, -0.425, 2.560), (0.095, 0.100, 0.054)),
                 ellipsoid(mirrored(p), (0.090, -0.415, 2.540), (0.052, 0.080, 0.045)))


def flattened(p, middle, radii, front, lean, soft):
    """An egg whose front is cut by a plane, with a round edge. front: y and z of a point of the plane, which leans back
    (positive) or forward by some degrees."""
    lean = np.radians(lean)
    plane = (p - v(0, *front)) @ v(0, -np.cos(lean), np.sin(lean))
    return -union(soft, -ellipsoid(p, middle, radii), -plane)


# Fitted to the outline of clay_bigfoot_ref_left_side.jpeg: under the nose his mouth goes down almost straight.
MUZZLE = ((0, -0.375, 2.360), (0.300, 0.242, 0.164), (-0.574, 2.400), -6.5, 0.083)


def skull(p):
    """The upper face is a flat, almost vertical plate with round edges. The muzzle below it has a flat front too."""
    upper = flattened(p, (0, -0.215, 2.545), (0.236, 0.270, 0.268), (-0.388, 2.62), 8, 0.070)
    return union(0.045, upper, flattened(p, *MUZZLE))


@functools.cache
def eye_seat():
    """The point of the skin in the middle of his left eye, and the direction the skin faces there."""
    at = v(EYE_AT[0], -0.7, EYE_AT[1])
    for _ in range(90):
        at[1] += skull(at[None])[0] * 0.7
    # Not turned sideways at all, because his right eye is a copy of the left one.
    return at, normalize(gradient(skull, at[None])[0] * (0, 1, 1))


def brow(p):
    """How much the skin rises under the hair: one wide, soft swelling, a little higher above each eye, where a
    shallow dip separates it from the flat skin around the eye."""
    x, z = np.abs(p[:, 0]), p[:, 2]
    middle = 2.760 + 0.014 * np.exp(-((x - 0.075) / 0.045) ** 2) - 0.030 * smoothstep(0.10, 0.19, x)
    much = 0.60 + 0.40 * np.exp(-((x - 0.078) / 0.045) ** 2)
    dip = 0.35 * np.exp(-((x - 0.076) / 0.036) ** 2 - ((z - 2.722) / 0.015) ** 2)
    return (much * np.exp(-((z - middle) / 0.027) ** 2) - dip) * smoothstep(0.20, 0.12, x) * smoothstep(-0.20, -0.27, p[:, 1])


def face_plain(p):
    # The nose melts into the muzzle below it, but ends before the flat skin of the eyes.
    soft = 0.040 + 0.045 * smoothstep(2.560, 2.500, p[:, 2])
    return union(soft, skull(p), nose(p)) - 0.020 * brow(p)


def nostrils(p):
    """Slanted ovals, low on the nose, closer together at the bottom."""
    q = mirrored(p) - v(0.062, -0.508, 2.550)
    c, s = np.cos(np.radians(35)), np.sin(np.radians(35))
    q = np.column_stack([q[:, 0] * c + q[:, 2] * s, q[:, 1], q[:, 2] * c - q[:, 0] * s])
    return ellipsoid(q, (0, 0, 0), (0.025, 0.045, 0.021))


def face(p):
    """The face with the details that only exist in the textures: nostrils and smile lines."""
    q = mirrored(p)
    d = subtract(0.012, face_plain(p), nostrils(p))
    # The lips bulge a little and roll into the mouth.
    upper, lower = mouth(np.clip(p[:, 0] / MOUTH_HALF, -1, 1))
    gap = np.hypot(np.maximum(np.abs(p[:, 2] - (upper + lower) / 2) - (upper - lower) / 2, 0), np.maximum(q[:, 0] - MOUTH_HALF, 0))
    lip = (0.0045 * np.exp(-((gap - 0.022) / 0.014) ** 2) - 0.006 * smoothstep(0.020, 0, gap)) * (p[:, 1] < -0.40)
    return d - lip


def ears(p):
    q = mirrored(p)
    d = ellipsoid(q, (0.372, -0.050, 2.615), (0.050, 0.082, 0.104))
    return subtract(0.016, d, ellipsoid(q, (0.420, -0.082, 2.615), (0.036, 0.044, 0.064)))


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
        d = union(0.020, d, union(0.03, capsule(q, a, b, r, r), capsule(q, b, c, r, r * 0.92)))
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


# ---------------------------------------------------------------- surfaces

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


def scatter(points, spacing):
    """Evenly spaced random subset of points. spacing: one distance for all, or one per point."""
    spacing = np.broadcast_to(spacing, len(points))
    tree = KDTree(len(points))
    for i, p in enumerate(points):
        tree.insert(p, i)
    tree.balance()
    free, taken = np.ones(len(points), dtype=bool), []
    for i in rng.permutation(len(points)):
        if free[i]:
            taken.append(i)
            free[[j for _, j, _ in tree.find_range(points[i], spacing[i])]] = False
    return points[np.array(taken)]
