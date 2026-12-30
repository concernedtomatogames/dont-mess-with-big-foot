"""The shape of Yogurt, Bigfoot's dog, as distance functions: negative inside, positive outside, in meters.

Everything was measured from reference.jpg, where one pixel is about one millimeter. Blender axes: Z up, the dog faces -Y,
its left side is +X. SIDE and FRONT are the two cameras of the photo, solved from the feet, the eyes, the nose and the tail,
so a point of the model can be compared with a pixel of the photo, and the patches can be drawn in pixels of the photo.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "BigFoot"))
from shapes import capsule, ellipsoid, mirrored, noise, normalize, smoothstep, subtract, union, v  # noqa: E402,F401

# Direction in radians, height in radians, distance in meters, middle of the picture in pixels, pixels per meter.
TARGET = v(0, 0, 0.25)
SIDE = (np.radians(-72.761), np.radians(6.663), 2.793, 915.623, 400.908, 1000.212)
FRONT = (np.radians(-11.037), np.radians(7.175), 2.610, 283.997, 394.324, 954.062)


def camera_axes(camera):
    """From the target to the camera, right and up."""
    turn, height = camera[:2]
    away = v(np.cos(height) * np.sin(turn), -np.cos(height) * np.cos(turn), np.sin(height))
    right = normalize(np.cross(-away, v(0, 0, 1)))
    return away, right, np.cross(right, -away)


def photo(p, camera):
    """The pixel of the photo where each point is seen."""
    _, _, distance, x, y, scale = camera
    away, right, up = camera_axes(camera)
    q = p - TARGET
    size = scale * distance / (distance - q @ away)
    return np.column_stack([x + size * (q @ right), y - size * (q @ up)])


CORNERS = v((1, -1, -1), (-1, -1, 1), (-1, 1, -1), (1, 1, 1))


def gradient(field, p, e=0.0012):
    return normalize(level_and_slope(field, p, e)[1])


def level_and_slope(field, p, e):
    """The value of a field and the direction in which it grows, from four places around each point."""
    d = np.concatenate([field(p + e * c) for c in CORNERS]) if len(p) > 4000 else field((p + e * CORNERS[:, None]).reshape(-1, 3))
    d = d.reshape(4, -1)
    return d.mean(axis=0), CORNERS.T.dot(d).T / (4 * e)


def project(field, p, steps=4):
    for _ in range(steps):
        d, slope = level_and_slope(field, p, 0.0012)
        p = p - (d / np.maximum(np.einsum("ij,ij->i", slope, slope), 0.25))[:, None] * slope
    return p


def chain(p, points, radii):
    """A tube through the points. Also returns how far along it, from 0 to 1, the closest place is."""
    best, along = np.full(len(p), 1e9), np.zeros(len(p))
    count = len(points) - 1
    for i in range(count):
        a, b = points[i], points[i + 1]
        ab = b - a
        h = np.clip((p - a) @ ab / (ab @ ab), 0, 1)
        d = np.linalg.norm(p - a - h[:, None] * ab, axis=1) - (radii[i] + (radii[i + 1] - radii[i]) * h)
        closer = d < best
        best[closer], along[closer] = d[closer], (i + h[closer]) / count
    return best, along


def curve(points, count):
    """A smooth curve through the rows of points."""
    a = np.asarray(points, dtype=float)
    a = np.vstack([2 * a[0] - a[1], a, 2 * a[-1] - a[-2]])
    out = []
    for t in np.linspace(0, len(points) - 1, count):
        i = min(int(t), len(points) - 2)
        f = t - i
        p0, p1, p2, p3 = a[i:i + 4]
        out.append(0.5 * (2 * p1 + (p2 - p0) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f ** 2 + (3 * p1 - p0 - 3 * p2 + p3) * f ** 3))
    return np.array(out)


# ---------------------------------------------------------------- body and legs

def torso(p):
    return union(0.035,
                 capsule(p, (0, 0.127, 0.270), (0, -0.105, 0.268), 0.079, 0.090),
                 ellipsoid(p, (0, -0.138, 0.290), (0.080, 0.088, 0.096)),
                 capsule(p, (0, -0.160, 0.325), (0, -0.183, 0.425), 0.066, 0.054))


def front_legs(p):
    q = mirrored(p)
    leg = union(0.02,
                capsule(q, (0.050, -0.148, 0.225), (0.063, -0.158, 0.110), 0.041, 0.0275),
                capsule(q, (0.063, -0.158, 0.110), (0.070, -0.168, 0.040), 0.0275, 0.0265))
    return union(0.018, leg, ellipsoid(q, (0.072, -0.183, 0.017), (0.0275, 0.034, 0.025)))


def hind_legs(p):
    q = mirrored(p)
    leg = union(0.03,
                capsule(q, (0.041, 0.147, 0.235), (0.063, 0.180, 0.140), 0.056, 0.037),
                capsule(q, (0.063, 0.180, 0.140), (0.077, 0.201, 0.090), 0.037, 0.030),
                capsule(q, (0.077, 0.201, 0.090), (0.080, 0.203, 0.040), 0.030, 0.029))
    leg = union(0.02, leg, ellipsoid(q, (0.078, 0.217, 0.096), (0.017, 0.018, 0.022)))
    return union(0.018, leg, ellipsoid(q, (0.081, 0.191, 0.017), (0.0275, 0.037, 0.025)))


# ---------------------------------------------------------------- tail

# From the rump up, over and forward until the tip rests on the back: x, y, z and radius.
TAIL = v((0.000, 0.170, 0.290, 0.040), (-0.006, 0.193, 0.330, 0.031), (-0.014, 0.206, 0.372, 0.0285), (-0.024, 0.196, 0.408, 0.0285),
         (-0.032, 0.166, 0.427, 0.0285), (-0.036, 0.130, 0.418, 0.0265), (-0.035, 0.106, 0.394, 0.0235), (-0.032, 0.095, 0.366, 0.0205))
# The surface is built with the tip lifted this much, so that it never melts into the back, and lowered at the end.
TIP_LIFT = 0.013
TAIL_CURVE = curve(TAIL, 36)


def tip_drop(p):
    """How much each point of the tail has to go down for the tip to rest on the back."""
    d, along = chain(p, LIFTED[:, :3], LIFTED[:, 3])
    return TIP_LIFT * smoothstep(0.60, 1.0, along) * (d < 0.006) * (along > 0.5)


LIFTED = TAIL_CURVE.copy()
LIFTED[:, 2] += TIP_LIFT * smoothstep(0.60, 1.0, np.linspace(0, 1, len(LIFTED)))


def tail(p):
    return chain(p, LIFTED[:, :3], LIFTED[:, 3])


# ---------------------------------------------------------------- head

def skull(p):
    head = union(0.035,
                 ellipsoid(p, (0, -0.186, 0.462), (0.062, 0.062, 0.056)),
                 capsule(p * (0.93, 1, 1), (0, -0.215, 0.453), (0, -0.289, 0.4535), 0.049, 0.0345))
    # A low brow makes the face steeper where the eyes are.
    return union(0.012, head, ellipsoid(mirrored(p), (0.019, -0.212, 0.490), (0.027, 0.029, 0.026)))


class Ear:
    """A flat lump of clay with a scoop taken out of its front. lumps: middle and radius along the ear and across it."""

    def __init__(self, root, tip, forward, lumps, thick, curl):
        self.root, self.long = v(*root), normalize(v(*tip) - v(*root))
        self.out = normalize(v(*forward) - (v(*forward) @ self.long) * self.long)
        self.wide = np.cross(self.out, self.long)
        self.wide *= np.sign(self.wide[2])
        self.lumps, self.thick, self.curl = lumps, thick, curl

    def local(self, p):
        q = p - self.root
        return q @ self.long, q @ self.wide, q @ self.out

    def __call__(self, p, hollow=1.0):
        """hollow: 1 for the whole scoop, 0 for the lump before it, -1 for a lump more than twice as thick."""
        fat, hollow = self.thick * (1 + 1.3 * max(0, -hollow)), max(0, hollow)
        a, b, c = self.local(p)
        # The tip bends forward.
        q = np.column_stack([a, b, c - self.curl * np.clip(a / 0.1, 0, 1.4) ** 2])
        lump = union(0.008, *(ellipsoid(q, (x, y, 0), (rx, ry, fat)) for x, y, rx, ry in self.lumps))
        scoop = union(0.004, *(ellipsoid(q, (x - 0.002, y, self.thick * 1.25), (rx - 0.0085, ry - 0.0075, self.thick * 1.10)) for x, y, rx, ry in self.lumps))
        cut = subtract(0.007, lump, scoop) if hollow else lump
        return lump + (cut - lump) * hollow


# The photo shows two different ears: the right one is round and cupped, the left one is longer and stands up.
RIGHT_EAR = Ear((-0.043, -0.152, 0.489), (-0.103, -0.190, 0.503), (0.10, -1, -0.10), [(0.034, 0.0, 0.050, 0.035)], 0.0115, 0.010)
LEFT_EAR = Ear((0.038, -0.168, 0.490), (0.131, -0.196, 0.514), (0.10, -1, -0.12),
               [(0.040, 0.001, 0.050, 0.034), (0.079, 0.003, 0.043, 0.026)], 0.0112, 0.012)


def ears(p, hollow=1.0):
    return np.minimum(RIGHT_EAR(p, hollow), LEFT_EAR(p, hollow))


def cheeks(p):
    """The mass of combed clay from the ears down to the neck."""
    return capsule(mirrored(p), (0.052, -0.167, 0.480), (0.051, -0.165, 0.400), 0.022, 0.016)


def body(p, hollow=1.0):
    """The whole dog without the nose, the eyes and the hair."""
    d = union(0.030, torso(p), hind_legs(p))
    d = union(0.030, d, front_legs(p))
    d = union(0.030, d, skull(p))
    d = union(0.020, d, cheeks(p))
    d = union(0.014, d, ears(p, hollow))
    t, along = tail(p)
    # Only the first half of the tail melts into the body.
    d = np.where(along < 0.5, union(0.028, d, t), np.minimum(d, t))
    return union(0.006, np.maximum(d, -p[:, 2]), np.maximum(d, -p[:, 2]) + 0.006 * 0) + 0.0015


NOSE_AT = v(0, -0.3125, 0.4710)


def nose(p):
    """Wide on top and narrow below, with two nostrils."""
    q = p - NOSE_AT
    narrow = 1 + 0.35 * smoothstep(0.002, -0.013, q[:, 2])
    d = ellipsoid(q * np.column_stack([narrow, np.ones(len(q)), np.ones(len(q))]), (0, 0, 0), (0.0168, 0.0135, 0.0125))
    return subtract(0.003, d, ellipsoid(mirrored(q), (0.0085, -0.0125, -0.0035), (0.0036, 0.0050, 0.0030)))


# ---------------------------------------------------------------- places

# As round and as small as Bigfoot's: a slice of a ball, almost flush with the face.
EYE_FROM, EYE_WAY = v(0.012, -0.200, 0.4865), normalize(v(0.38, -0.90, 0.04))
EYE_RADIUS, EYE_RISE, EYE_EDGE = 0.0095, 0.0050, 0.0020
MOUTH_CORNER, MOUTH_TIP = v(0, -0.243, 0.4405), v(0, -0.330, 0.4365)


def march(field, start, way, far=0.12):
    """The points where rays from inside leave the surface. way: one direction or one per row."""
    ways = np.atleast_2d(way)
    at = start + ways * far
    for _ in range(80):
        d = field(at)
        at = at - ways * d[:, None] * 0.7
        if np.abs(d).max() < 1e-5:
            break
    return at if np.ndim(way) == 2 else at[0]


def side_point(px, x, camera=SIDE):
    """The point of the plane at x that the photo shows in a pixel."""
    _, _, distance, cx, cy, scale = camera
    away, right, up = camera_axes(camera)
    eye = TARGET + away * distance
    way = -away * distance + right * (px[0] - cx) / scale - up * (px[1] - cy) / scale
    return eye + way * (x - eye[0]) / way[0]


# The collar goes around the neck on a plane across it.
COLLAR_AT, COLLAR_AXIS = v(0, -0.158, 0.366), normalize(v(0, -0.30, 0.95))
