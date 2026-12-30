"""The shape of Bigfoot as distance functions: negative inside, positive outside, in meters.

Proportions were measured from Assets/REFERENCES/clay_bigfoot_ref_front.jpeg, with a height of 3 m.
Blender axes: Z up, Bigfoot faces -Y, his left side is +X.
"""
import functools
import math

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
                 ellipsoid(q, (0, 0, 2.595), (0.190, 1, 0.225)),
                 ellipsoid(q, (0, 0, 2.490), (0.215, 1, 0.130)),
                 ellipsoid(q, (0, 0, 2.335), (0.285, 1, 0.170)))


def hair_shell(p):
    return union(0.16,
                 ellipsoid(p, (0, 0.05, 2.74), (0.235, 0.285, 0.265)),
                 ellipsoid(p, (0, 0.03, 2.56), (0.345, 0.385, 0.33)),
                 ellipsoid(p, (0, 0.04, 2.30), (0.430, 0.420, 0.30)),
                 ellipsoid(p, (0, -0.20, 2.17), (0.31, 0.22, 0.15)))


def fur(p):
    """Everything that has fur, as one surface: body, arms, legs and head. The face sits in a shallow hollow."""
    d = union(0.05, body(p), hair_shell(p))
    return subtract(0.02, d, np.maximum(face_outline(p) - 0.004, p[:, 1] + 0.23))


# ---------------------------------------------------------------- skin

# Round beads that rest on the skin. EYE_PROUD: how far their middle is in front of it, so no skin covers their outline.
EYE_AT, EYE_RADIUS, EYE_PROUD = (0.080, 2.664), 0.036, 0.010
# The middle line of a brow, from the nose outwards: x, z. High arches look astonished; high inner ends look tender.
BROW = ((0.031, 2.757), (0.082, 2.803), (0.146, 2.722))


def mouth(t):
    """Upper and lower edge of the smile, for t from -1 (his right corner) to 1."""
    return 2.352 + 0.020 * t ** 2, 2.300 + 0.072 * np.abs(t) ** 2.4


MOUTH_HALF = 0.225


def nose(p):
    """One broad ape nose: a bridge that starts just below the eyes and widens into a pad with a low wing on each side."""
    return union(0.050,
                 capsule(p, (0, -0.330, 2.655), (0, -0.405, 2.575), 0.022, 0.056),
                 ellipsoid(p, (0, -0.425, 2.543), (0.095, 0.100, 0.056)),
                 ellipsoid(mirrored(p), (0.090, -0.415, 2.520), (0.052, 0.080, 0.044)))


def skull(p):
    return union(0.05,
                 ellipsoid(p, (0, -0.215, 2.590), (0.235, 0.170, 0.262)),
                 ellipsoid(p, (0, -0.375, 2.330), (0.300, 0.245, 0.172)))


@functools.cache
def eye_seat():
    """Where his left eye touches the skin, and the direction the skin faces there."""
    at = v(EYE_AT[0], -0.7, EYE_AT[1])
    for _ in range(90):
        at[1] += skull(at[None])[0] * 0.7
    # Turned a little to the front, so the skin hides nothing of the eye.
    return at, normalize(gradient(skull, at[None])[0] + v(0, -0.3, 0))


def brow(p, width):
    """How much the skin rises for the brows: 1 in the middle of each one, fading softly to its ends and sides."""
    q = mirrored(p)[:, [0, 2]]
    start, bend, end = np.array(BROW)
    s = np.linspace(0, 1, 25)[:, None]
    line = (1 - s) ** 2 * start + 2 * s * (1 - s) * bend + s ** 2 * end
    rise = np.zeros(len(p))
    for at, t in zip(line, s[:, 0]):
        much = 0.25 + 0.75 * math.sin(math.pi * t) ** 0.6
        rise = np.maximum(rise, much * np.exp(-np.sum((q - at) ** 2, axis=1) / width ** 2))
    return rise * smoothstep(-0.20, -0.27, p[:, 1])


def face_plain(p):
    q = mirrored(p)
    d = union(0.060, skull(p), nose(p))
    # The skin around the eyes is flat: no sockets and no eyelids.
    at, out = eye_seat()
    flat = smoothstep(0.100, 0.034, np.hypot(q[:, 0] - at[0], q[:, 2] - at[2])) * smoothstep(-0.20, -0.27, p[:, 1])
    d = d * (1 - flat) + ((q - at) @ out) * flat
    return d - 0.017 * brow(p, 0.030)


def nostrils(p):
    """Slanted ovals, low on the nose, closer together at the bottom."""
    q = mirrored(p) - v(0.060, -0.508, 2.528)
    c, s = np.cos(np.radians(35)), np.sin(np.radians(35))
    q = np.column_stack([q[:, 0] * c + q[:, 2] * s, q[:, 1], q[:, 2] * c - q[:, 0] * s])
    return ellipsoid(q, (0, 0, 0), (0.025, 0.045, 0.018))


def face(p):
    """The face with the details that only exist in the textures: nostrils, smile lines and the
    edges of the brows."""
    q = mirrored(p)
    d = subtract(0.012, face_plain(p), nostrils(p))
    # The lips bulge a little and roll into the mouth.
    upper, lower = mouth(np.clip(p[:, 0] / MOUTH_HALF, -1, 1))
    gap = np.hypot(np.maximum(np.abs(p[:, 2] - (upper + lower) / 2) - (upper - lower) / 2, 0), np.maximum(q[:, 0] - MOUTH_HALF, 0))
    lip = (0.0045 * np.exp(-((gap - 0.022) / 0.014) ** 2) - 0.006 * smoothstep(0.020, 0, gap)) * (p[:, 1] < -0.40)
    return d - lip - 0.014 * brow(p, 0.017)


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
