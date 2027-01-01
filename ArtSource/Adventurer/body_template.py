"""The body every human character shares: head with a face ready to rig, and a thin body with small shoulders.

Everything is in meters. Blender axes: Z up, the character faces -Y, their left side is +X. Head parts are measured from
the chin, which sits at CHIN above the ground. Proportions come from the reference photo: 1 pixel is 0.667 mm.
"""
import functools
import math

import bmesh
import bpy
import numpy as np

CHIN = 1.25
EYE = (0.093, 0.217)            # center, x and z from the chin
EYE_OPEN = (0.0345, 0.0295)     # half width and half height of the opening
EYE_BALL = 0.045
MOUTH = (0.0, 0.050)
MOUTH_OPEN = (0.045, 0.017)
LID = 0.0026                    # how far the eyelid stays in front of the eyeball
KEYS = ("Blink_L", "Blink_R", "MouthClosed", "Fear", "Calm")


def smooth(a, b, x):
    t = np.clip((np.asarray(x, dtype=float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def spline(points, count):
    """Catmull-Rom through the points, `count` samples."""
    p = np.array(points, dtype=float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for t in np.linspace(0, len(p) - 3, count):
        i = min(int(t), len(p) - 4)
        f = t - i
        a, b, c, d = p[i:i + 4]
        out.append(0.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3))
    return np.array(out)


class Part:
    """A piece of mesh. `uv` is in meters along the surface, so patterns such as knit keep their size."""

    def __init__(self):
        self.v, self.f, self.mat, self.uv, self.keys, self.group = [], [], [], [], {}, []

    def vert(self, p, group="Head"):
        self.v.append(np.array(p, dtype=float))
        self.group.append(group)
        return len(self.v) - 1

    def face(self, idx, mat, uv=None):
        self.f.append(tuple(idx))
        self.mat.append(mat)
        self.uv.append(uv)

    def key(self, name, i, p):
        self.keys.setdefault(name, {})[i] = np.array(p, dtype=float)

    def add(self, other, move=(0, 0, 0)):
        n, move = len(self.v), np.array(move, dtype=float)
        self.v += [p + move for p in other.v]
        self.group += other.group
        self.f += [tuple(i + n for i in f) for f in other.f]
        self.mat += other.mat
        self.uv += other.uv
        for name, moved in other.keys.items():
            for i, p in moved.items():
                self.key(name, i + n, p + move)
        return self

    def mirrored(self):
        flip = np.array([-1, 1, 1.0])
        m = Part()
        m.v = [p * flip for p in self.v]
        m.group = [g.replace("_L", "_R") for g in self.group]
        m.f = [tuple(reversed(f)) for f in self.f]
        m.mat = list(self.mat)
        m.uv = [None if u is None else [(-a, b) for a, b in reversed(u)] for u in self.uv]
        for name, moved in self.keys.items():
            other = name[:-2] + "_R" if name.endswith("_L") else name
            for i, p in moved.items():
                m.key(other, i, p * flip)
        return m

    def without(self, drop):
        """A copy without the faces where drop(center, material) is true, and without the points they leave behind."""
        m, new = Part(), {}
        for f, mat, uv in zip(self.f, self.mat, self.uv):
            if drop(np.mean([self.v[i] for i in f], axis=0), mat):
                continue
            for i in f:
                if i not in new:
                    new[i] = m.vert(self.v[i], self.group[i])
            m.face([new[i] for i in f], mat, uv)
        for name, moved in self.keys.items():
            for i, p in moved.items():
                if i in new:
                    m.key(name, new[i], p)
        return m

    def welded(self, distance=1e-4):
        """A copy with the points that share a place joined."""
        m, seen, new = Part(), {}, []
        for i, p in enumerate(self.v):
            place = tuple(np.round(p / distance).astype(int))
            if place not in seen:
                seen[place] = m.vert(p, self.group[i])
            new.append(seen[place])
        for f, mat, uv in zip(self.f, self.mat, self.uv):
            m.face([new[i] for i in f], mat, uv)
        for name, moved in self.keys.items():
            for i, p in moved.items():
                m.key(name, new[i], p)
        return m

    def triangles(self):
        return sum(len(f) - 2 for f in self.f)


# ---------------------------------------------------------------- head

HEAD_MID = np.array([0, 0.0, 0.22])


def head_level(p):
    """1 on the surface of the bare head, less inside. A box with very round corners and a squared jaw."""
    x, y, z = p[:, 0], p[:, 1], p[:, 2]
    width = 0.150 + 0.013 * smooth(0.02, 0.20, z) - 0.006 * smooth(0.30, 0.44, z)
    depth = np.where(y < 0, 0.157, 0.172)
    # The jaw rises towards the neck, and its corners sit higher than the chin.
    low = 0.22 - 0.062 * smooth(-0.09, 0.15, y) - 0.026 * np.minimum(np.abs(x) / 0.15, 1) ** 1.6
    tall = np.where(z < 0.22, low, 0.215)
    flat = 4.4
    sides = (np.abs(x / width) ** flat + np.abs(y / depth) ** flat) ** (1 / flat)
    up = np.where(z < 0.22, 6.0, 2.9)
    return (sides ** up + np.abs((z - 0.22) / tall) ** up) ** (1 / up)


def on_head(p):
    """Slide points along the ray from the middle of the head until they touch its surface."""
    p = np.atleast_2d(np.asarray(p, dtype=float))
    ray = p - HEAD_MID
    a, b = np.full(len(p), 0.05), np.full(len(p), 6.0)
    for _ in range(26):
        m = (a + b) / 2
        inside = head_level(HEAD_MID + ray * m[:, None]) < 1
        a, b = np.where(inside, m, a), np.where(inside, b, m)
    return HEAD_MID + ray * a[:, None]


def face_y(x, z):
    """How far forward the face is at x, z."""
    x, z = np.broadcast_arrays(np.asarray(x, dtype=float), np.asarray(z, dtype=float))
    a, b = np.full(x.shape, -0.3), np.zeros(x.shape)
    for _ in range(26):
        m = (a + b) / 2
        inside = head_level(np.stack([x.ravel(), m.ravel(), z.ravel()], 1)).reshape(x.shape) < 1
        a, b = np.where(inside, a, m), np.where(inside, m, b)
    return b


EYE_Y = float(face_y(*EYE)) + 0.0400


def ball_y(x, z):
    return EYE_Y - np.sqrt(np.maximum(EYE_BALL ** 2 - (x - EYE[0]) ** 2 - (z - EYE[1]) ** 2, 0))


def lid_point(x, z, out=LID):
    return np.array([x, min(float(face_y(x, z)), float(ball_y(x, z)) - out), z])


@functools.lru_cache(maxsize=None)
def head_part():
    """The head with holes for eyes and mouth already looped. Shared: copy it before changing it."""
    half = [0, .021, .043, .060, .077, .093, .109, .126, .143, .160]
    xs = [-x for x in reversed(half[1:])] + half
    ys = [-.155, -.135, -.108, -.075, -.035, .01, .055, .10, .14, .17]
    zs = [0, .017, .034, .050, .066, .084, .106, .130, .152, .173, .188, .203, .217, .231, .246, .261,
          .283, .308, .335, .363, .39, .415, .435]
    nx, ny, nz = len(xs) - 1, len(ys) - 1, len(zs) - 1
    mid = len(half) - 1
    part, ids = Part(), {}

    def at(i, j, k):
        if (i, j, k) not in ids:
            ids[i, j, k] = part.vert((xs[i], ys[j], zs[k]))
        return ids[i, j, k]

    eyes = [(mid + 2, mid + 8, 9, 15), (mid - 8, mid - 2, 9, 15)]
    mouth = (mid - 3, mid + 3, 1, 5)
    holes = eyes + [mouth]
    for i in range(nx):
        for k in range(nz):
            if not any(a <= i < b and c <= k < d for a, b, c, d in holes):
                part.face((at(i, 0, k), at(i + 1, 0, k), at(i + 1, 0, k + 1), at(i, 0, k + 1)), "Skin")
            part.face((at(i + 1, ny, k), at(i, ny, k), at(i, ny, k + 1), at(i + 1, ny, k + 1)), "Skin")
    for j in range(ny):
        for k in range(nz):
            part.face((at(0, j + 1, k), at(0, j, k), at(0, j, k + 1), at(0, j + 1, k + 1)), "Skin")
            part.face((at(nx, j, k), at(nx, j + 1, k), at(nx, j + 1, k + 1), at(nx, j, k + 1)), "Skin")
        for i in range(nx):
            part.face((at(i, j + 1, 0), at(i + 1, j + 1, 0), at(i + 1, j, 0), at(i, j, 0)), "Skin")
            part.face((at(i, j, nz), at(i + 1, j, nz), at(i + 1, j + 1, nz), at(i, j + 1, nz)), "Skin")
    grid = len(part.v)

    def border(a, b, c, d):
        """The points around a hole, counterclockwise seen from the front, with their direction from its middle."""
        cells = [(i, c) for i in range(a, b)] + [(b, k) for k in range(c, d)] + \
                [(i, d) for i in range(b, a, -1)] + [(a, k) for k in range(d, c, -1)]
        out = []
        for i, k in cells:
            u, w = 2 * (i - a) / (b - a) - 1, 2 * (k - c) / (d - c) - 1
            out.append((ids[i, 0, k], np.array([u * math.sqrt(1 - w * w / 2), w * math.sqrt(1 - u * u / 2)])))
        return out

    def rings(edge, points, mats):
        last = [i for i, _ in edge]
        made = []
        for ring, mat in zip(points, mats):
            new = [part.vert(p) for p in ring]
            n = len(new)
            for m in range(n):
                part.face((last[m], last[(m + 1) % n], new[(m + 1) % n], new[m]), mat)
            last = new
            made.append(new)
        return made

    # Eyes: loops from the face to the edge of the eyelids, then a lip that goes in behind them.
    for side, hole in zip((1, -1), eyes):
        edge = border(*hole)
        name = "Blink_L" if side > 0 else "Blink_R"
        sizes = [1.36, 1.25, 1.16, 1.08, 1.02, 0.985, 0.99]
        shapes = []
        for n, size in enumerate(sizes):
            ring = []
            for _, d in edge:
                x, z = EYE[0] + side * d[0] * EYE_OPEN[0] * size, EYE[1] + d[1] * EYE_OPEN[1] * size
                p = lid_point(x, z, LID if n < 5 else LID * 0.5)
                if n in (3, 4):
                    p[1] -= 0.0012
                if n == 6:
                    p[1] += 0.009
                ring.append(p * (side, 1, 1))
            shapes.append(ring)
        made = rings(edge, shapes, ["Skin"] * 4 + ["Lid"] * 3)
        amount = [0.0, 0.16, 0.42, 0.74, 1, 1, 1]
        for n, ring in enumerate(made):
            for i, (_, d) in zip(ring, edge):
                p = part.v[i] * (side, 1, 1)
                upper = d[1] >= -1e-6
                u = np.clip((p[0] - EYE[0]) / (EYE_OPEN[0] * 1.02), -1, 1)
                slit = EYE[1] - EYE_OPEN[1] * (0.22 * (1 - u * u))
                slit += -0.0007 if upper else 0.0007    # overlap a little, so no eye shows between them

                def lid(shut, spread=1.0):
                    z = p[2] + (slit - p[2]) * amount[n] * shut
                    x = EYE[0] + (p[0] - EYE[0]) * spread
                    q = lid_point(x, z, LID if n < 5 else LID * 0.4)
                    q[1] -= 0.0012 if n in (3, 4) else 0
                    # Shape keys move points in a straight line, so a half closed lid would cut into the round eye.
                    # A closed lid that bulges keeps it in front all the way.
                    q[1] -= 0.0030 * amount[n] * shut * (1 - u * u) if shut > 0.9 else 0
                    q[1] += 0.004 if n == 6 else 0
                    return q * (side, 1, 1)

                part.key(name, i, lid(1.0))
                # Calm: heavy upper eyelids. Fear: both eyelids pull away from the eye.
                part.key("Calm", i, lid(0.52 if upper else 0.10))
                part.key("Fear", i, lid(-0.30 if upper else -0.16, 1 + 0.06 * amount[n]))

    # Mouth: loops around the lips, then a pocket for teeth and tongue.
    edge = border(*mouth)
    grow = [0.0095, 0.0055, 0.0022, 0.0, -0.0025, 0.005, 0.008, -0.004]
    deep = [0.0, -0.0012, -0.0034, -0.0022, 0.005, 0.018, 0.045, 0.075]
    shapes = []
    for g, d_y in zip(grow, deep):
        ring = []
        for _, d in edge:
            x = MOUTH[0] + d[0] * (MOUTH_OPEN[0] + g)
            z = MOUTH[1] + d[1] * (MOUTH_OPEN[1] + g) - 0.004 * d[0] ** 2
            ring.append((x, float(face_y(x, z)) + d_y, z))
        shapes.append(ring)
    made = rings(edge, shapes, ["Skin"] * 2 + ["Lip"] * 2 + ["Mouth"] * 4)
    back = part.vert(np.mean([part.v[i] for i in made[-1]], axis=0) + (0, 0.004, 0))
    for m in range(len(edge)):
        part.face((made[-1][m], made[-1][(m + 1) % len(edge)], back), "Mouth")
    amount = [0.35, 0.65, 0.92, 1, 1, 0.8, 0.2, 0]
    for n, ring in enumerate(made):
        for i, (_, d) in zip(ring, edge):
            p = part.v[i]
            # Closed, the lips meet in the slight frown of the reference.
            line = MOUTH[1] + 0.004 - 0.009 * d[0] ** 2 + (grow[n] if d[1] > 0 else -grow[n]) * abs(d[1]) * (n < 4)
            part.key("MouthClosed", i, (p[0], p[1], p[2] + (line - p[2]) * amount[n]))
            w = amount[n]
            part.key("Calm", i, (p[0] * (1 + 0.10 * w), p[1],
                                 p[2] + w * (0.012 * d[0] ** 2 - 0.35 * MOUTH_OPEN[1] * d[1] * (1 - d[0] ** 2))))
            part.key("Fear", i, (p[0] * (1 + 0.08 * w), p[1], p[2] + w * (-0.007 * max(-d[1], 0) - 0.007 * d[0] ** 2)))

    # Even out the grid between the features and lay it back on the head.
    v = np.array(part.v)
    v[:grid] = on_head(v[:grid])
    near = [set() for _ in part.v]
    for f in part.f:
        for a, b in zip(f, f[1:] + f[:1]):
            near[a].add(b)
            near[b].add(a)
    near = [sorted(n) for n in near]
    for _ in range(14):
        mean = np.array([v[n].mean(axis=0) for n in near[:grid]])
        v[:grid] = on_head(v[:grid] * 0.5 + mean * 0.5)
    part.v = list(v)
    return part


def sphere_front(center, radius, rings, segments, group):
    """A ball whose pole looks forward, so the iris is made of whole rings."""
    part = Part()
    pole = part.vert(np.array(center) - (0, radius, 0), group)
    last = None
    for n, a in enumerate(rings):
        ring = [part.vert(np.array(center) + radius * np.array(
            [math.sin(a) * math.cos(t), -math.cos(a), math.sin(a) * math.sin(t)]), group)
            for t in np.linspace(0, 2 * math.pi, segments, endpoint=False)]
        for m in range(segments):
            o = (m + 1) % segments
            f = (pole, ring[m], ring[o]) if last is None else (last[m], ring[m], ring[o], last[o])
            # Pattern coordinates are measured from the pole, so the iris is painted as a perfect circle.
            part.face(f, "Eye", [((part.v[i][0] - center[0]), (part.v[i][2] - center[2])) for i in f])
        last = ring
    return part


def rounded_box(center, half, steps, power, shape=None, mat="Skin", group="Head", open_back=False):
    part, ids = Part(), {}
    sx, sy, sz = (steps,) * 3 if np.ndim(steps) == 0 else steps
    lines = [np.linspace(-1, 1, n + 1) for n in (sx, sy, sz)]

    def at(*c):
        if c not in ids:
            p = np.array([math.tan(line[i] * math.pi / 4) for line, i in zip(lines, c)])
            p = p / (np.abs(p) ** power).sum() ** (1 / power)
            q = p * half
            if shape:
                q = shape(p, q)
            ids[c] = part.vert(np.array(center) + q, group)
        return ids[c]

    for a in range(sx):
        for b in range(sz):
            part.face((at(a, 0, b), at(a + 1, 0, b), at(a + 1, 0, b + 1), at(a, 0, b + 1)), mat)
            if not open_back:
                part.face((at(a + 1, sy, b), at(a, sy, b), at(a, sy, b + 1), at(a + 1, sy, b + 1)), mat)
        for b in range(sy):
            part.face((at(a, b + 1, 0), at(a + 1, b + 1, 0), at(a + 1, b, 0), at(a, b, 0)), mat)
            part.face((at(a, b, sz), at(a + 1, b, sz), at(a + 1, b + 1, sz), at(a, b + 1, sz)), mat)
    for a in range(sy):
        for b in range(sz):
            part.face((at(0, a + 1, b), at(0, a, b), at(0, a, b + 1), at(0, a + 1, b + 1)), mat)
            part.face((at(sx, a, b), at(sx, a + 1, b), at(sx, a + 1, b + 1), at(sx, a, b + 1)), mat)
    return part


def nose_part():
    """A squared block that widens and comes forward towards its tip, with very round corners."""
    def shape(p, q):
        t = (1 - p[2]) / 2
        return np.array([q[0] * (0.68 + 0.32 * t), q[1] * (0.62 + 0.38 * t) - 0.012 * t, q[2]])
    y = float(face_y(0, 0.18))
    return rounded_box((0, y + 0.004, 0.180), (0.0335, 0.046, 0.0585), 6, 5.0, shape, "Nose", open_back=True)


def ear_part():
    """The left ear: a shell with a rolled rim and a hollow."""
    part = Part()
    seg = 14
    rows = [(0.80, -0.012), (0.96, 0.006), (1.0, 0.017), (0.93, 0.024), (0.76, 0.021), (0.52, 0.010), (0.25, 0.007)]
    last = None
    for n, (size, out) in enumerate(rows):
        ring = []
        for t in np.linspace(0, 2 * math.pi, seg, endpoint=False):
            y, z = math.cos(t), math.sin(t)
            wide = 0.033 * (1 + 0.16 * z)
            back = y * wide * size + 0.004 * z
            ring.append(part.vert((0.1555 + out + max(back, -0.01) * 0.42, 0.012 + back, 0.165 + z * 0.054 * size)))
        if last:
            for m in range(seg):
                o = (m + 1) % seg
                part.face((last[m], last[o], ring[o], ring[m]), "Skin")
        last = ring
    part.face(last, "Skin")
    return part


def teeth_and_tongue():
    part = Part()
    y0 = float(face_y(0, MOUTH[1])) + 0.011
    for z0, z1, group in ((0.0720, 0.0590, "Head"), (0.0325, 0.0400, "Jaw")):
        rows = []
        for x in np.linspace(-1, 1, 9):
            px, py = 0.040 * math.sin(x * 1.35) / math.sin(1.35), y0 + 0.030 * (1 - math.cos(x * 1.35))
            rows.append([part.vert((px, py, z0), group), part.vert((px, py - 0.0005, z1), group),
                         part.vert((px * 0.88, py + 0.006, z1), group), part.vert((px * 0.88, py + 0.006, z0), group)])
        for a, b in zip(rows, rows[1:]):
            for n in range(3):
                q = (a[n], b[n], b[n + 1], a[n + 1])
                part.face(q if z0 < z1 else q[::-1], "Teeth")
        for end, turn in ((rows[0], 1), (rows[-1], -1)):
            part.face(end[::turn if z0 < z1 else -turn], "Teeth")
    part.add(rounded_box((0, y0 + 0.036, 0.0375), (0.027, 0.027, 0.0075), 3, 2.4, None, "Tongue", "Jaw"))
    return part


def head_assembled(extra=(), hidden=lambda c, m: False):
    """The head and its loose parts. Faces where hidden(center, material) is true are left out."""
    head = Part().add(head_part().without(hidden))
    eye = sphere_front((EYE[0], EYE_Y, EYE[1]), EYE_BALL, [0.26, 0.50, 0.72, 0.94, 1.15], 20, "Eye_L")
    ear = ear_part()
    for p in (eye, eye.mirrored(), ear, ear.mirrored(), nose_part(), teeth_and_tongue(), *extra):
        head.add(p)
    return Part().add(head, (0, 0, CHIN))


# ---------------------------------------------------------------- body

SHOULDER = np.array([0.150, 0.004, 1.058])
ELBOW = np.array([0.268, 0.012, 0.895])
WRIST = np.array([0.372, -0.010, 0.745])
HIP = np.array([0.068, 0.004, 0.60])
KNEE = np.array([0.080, -0.004, 0.345])
ANKLE = np.array([0.086, 0.012, 0.085])


def body_part():
    cage = Part()
    torso = [  # height, half width, half depth, middle in y
        (1.335, .050, .050, .020), (1.245, .066, .064, .016), (1.165, .068, .066, .012), (1.128, .094, .076, .010),
        (1.098, .158, .080, .008), (1.040, .160, .092, .004), (0.965, .146, .098, .000), (0.875, .130, .092, .000),
        (0.785, .122, .088, .002), (0.700, .136, .096, .006), (0.625, .144, .100, .008)]
    rows = []
    for z, rx, ry, y in torso:
        rows.append([cage.vert((rx * math.sin(i * math.pi / 6), y - ry * math.cos(i * math.pi / 6), z), "Body")
                     for i in range(12)])
    for r in range(len(rows) - 1):
        for i in range(12):
            if r in (4, 5) and i in (2, 3, 8, 9):
                continue
            o = (i + 1) % 12
            cage.face((rows[r + 1][i], rows[r + 1][o], rows[r][o], rows[r][i]), "Skin")
    cage.face(rows[0][0:4] , "Skin")
    cage.face((rows[0][0], rows[0][3], rows[0][4], rows[0][11]), "Skin")
    cage.face((rows[0][11], rows[0][4], rows[0][5], rows[0][10]), "Skin")
    cage.face((rows[0][10], rows[0][5], rows[0][6], rows[0][9]), "Skin")
    cage.face(rows[0][6:10], "Skin")
    crotch = cage.vert((0, 0.010, 0.585), "Body")

    def tube(last, ring):
        for m in range(len(ring)):
            o = (m + 1) % len(ring)
            cage.face((last[m], last[o], ring[o], ring[m]), "Skin")
        return ring

    for side in (1, -1):
        flip = np.array([side, 1, 1.0])
        tag = "_L" if side > 0 else "_R"

        def put(p, group):
            return cage.vert(np.array(p) * flip, group + tag)

        def col(i):
            return i if side > 0 else (12 - i) % 12

        # Arm
        a, b, c = rows[4], rows[5], rows[6]
        ring = [a[col(2)], a[col(3)], a[col(4)], b[col(4)], c[col(4)], c[col(3)], c[col(2)], b[col(2)]]
        front = np.array([0, -1.0, 0])

        def across(center, along, r_up, r_front, group):
            along = along / np.linalg.norm(along)
            up = np.cross(front, along)
            up /= np.linalg.norm(up)
            up = up if up[2] > 0 else -up
            return [put(center + up * r_up * math.cos(t) + front * r_front * math.sin(t), group)
                    for t in (math.pi / 4 - n * math.pi / 4 for n in range(8))]

        upper, lower = ELBOW - SHOULDER, WRIST - ELBOW
        for t, r in ((0.22, .054), (0.55, .046), (0.90, .041)):
            ring = tube(ring, across(SHOULDER + upper * t, upper, r, r, "Arm"))
        for t, r in ((0.10, .040), (0.50, .039), (0.93, .031)):
            ring = tube(ring, across(ELBOW + lower * t, lower, r, r, "Arm"))

        # Hand: a palm three cells wide, one for each finger, and the thumb from its front edge.
        along = lower / np.linalg.norm(lower)
        up = np.cross(front, along)
        up = up / np.linalg.norm(up) * np.sign(up[2])

        def palm(dist, half, thick, lift=0.0):
            mid = WRIST + along * dist
            top = [put(mid + front * half * f + up * (thick + lift), "Hand") for f in (1, .36, -.36, -1)]
            low = [put(mid + front * half * f - up * (thick - lift), "Hand") for f in (1, .36, -.36, -1)]
            return top, low

        t1, l1 = palm(0.022, .039, .021)
        ring = tube(ring, t1 + l1[::-1])
        t2, l2 = palm(0.060, .047, .022)
        t3, l3 = palm(0.098, .047, .020)
        tube(ring, t2 + l2[::-1])
        ends = t3 + l3[::-1]
        n8 = t2 + l2[::-1]
        for m in range(8):
            if m != 7:
                cage.face((n8[m], n8[(m + 1) % 8], ends[(m + 1) % 8], ends[m]), "Skin")

        def digit(quad, steps, group="Hand"):
            for mid, half_a, half_b, ax_a, ax_b in steps:
                new = [put(mid + ax_a * half_a * p + ax_b * half_b * q, group) for p, q in
                       ((1, 1), (-1, 1), (-1, -1), (1, -1))]
                quad = tube(quad, new)
            cage.face(quad, "Skin")

        for n, (off, length) in enumerate(((.034, .070), (.0, .078), (-.034, .066))):
            quad = [t3[n], t3[n + 1], l3[n + 1], l3[n]]
            base = WRIST + along * 0.098 + front * off
            spread = along + front * off * 2.6
            steps = []
            for t, r in ((0.12, .0155), (0.55, .0155), (0.97, .0135)):
                bend = -up * 0.016 * t * t
                steps.append((base + spread * length * t + bend, r, r, front, up))
            digit(quad, steps)
        thumb = front * 0.80 + along * 0.62 - up * 0.18
        thumb /= np.linalg.norm(thumb)
        side_axis = np.cross(up, thumb)
        side_axis /= np.linalg.norm(side_axis)
        if np.dot(side_axis, along) > 0:
            side_axis = -side_axis
        base = WRIST + along * 0.078 + front * 0.045
        digit([t2[0], t3[0], l3[0], l2[0]],
              [(base + thumb * d, r, r, side_axis, up) for d, r in ((.014, .0175), (.040, .0165), (.066, .014))])

        # Leg
        last = rows[-1]
        ring = [last[col(i)] for i in range(7)] + [crotch]

        def level(mid, z, rx, ry):
            return [put((mid[0] + rx * math.sin(t), mid[1] - ry * math.cos(t), z), "Leg")
                    for t in ((n - 1) * math.pi / 4 for n in range(8))]

        for z, rx, ry in ((.555, .070, .086), (.460, .062, .070), (.365, .052, .056), (.320, .050, .054),
                          (.215, .048, .053), (.105, .038, .042)):
            t = (HIP[2] - z) / (HIP[2] - ANKLE[2])
            mid = HIP + (KNEE - HIP) * min(t * 2, 1) + (ANKLE - KNEE) * max(t * 2 - 1, 0)
            ring = tube(ring, level(mid, z, rx, ry))
        ankle = tube(ring, level(ANKLE, .070, .042, .048))
        sole = level(ANKLE, -.004, .044, .054)
        for m in range(8):
            if m not in (0, 1):
                o = (m + 1) % 8
                cage.face((ankle[m], ankle[o], sole[o], sole[m]), "Skin")
        cage.face((sole[0], sole[1], sole[2], sole[3]), "Skin")
        cage.face((sole[0], sole[3], sole[4], sole[7]), "Skin")
        cage.face((sole[7], sole[4], sole[5], sole[6]), "Skin")
        ring = [ankle[0], ankle[1], ankle[2], sole[2], sole[1], sole[0]]
        for y, wide, top in ((-.070, .043, .058), (-.125, .049, .044), (-.168, .041, .032)):
            mid = ANKLE[0] + (y + .07) * -0.12
            new = [put((mid + wide * s, y - (0.006 if s == 0 else 0), z), "Leg") for s, z in
                   ((-1, top * .9), (0, top), (1, top * .85), (1, -.004), (0, -.004), (-1, -.004))]
            ring = tube(ring, new)
        cage.face((ring[0], ring[1], ring[4], ring[5]), "Skin")
        cage.face((ring[1], ring[2], ring[3], ring[4]), "Skin")
    return subdivided(cage)


def subdivided(cage):
    """One level of Catmull-Clark, with normals pointing out."""
    mesh = bpy.data.meshes.new("cage")
    mesh.from_pydata([tuple(p) for p in cage.v], [], cage.f)
    names = sorted(set(cage.group))
    mesh.validate()
    obj = bpy.data.objects.new("cage", mesh)
    bpy.context.scene.collection.objects.link(obj)
    for name in names:
        obj.vertex_groups.new(name=name).add([i for i, g in enumerate(cage.group) if g == name], 1, "REPLACE")
    mod = obj.modifiers.new("s", "SUBSURF")
    mod.levels = mod.render_levels = 1
    done = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm = bmesh.new()
    bm.from_mesh(done)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    layer = bm.verts.layers.deform.active
    part = Part()
    for v in bm.verts:
        weights = dict(v[layer].items())
        part.vert(v.co, names[max(weights, key=weights.get)] if weights else "Body")
    for f in bm.faces:
        part.face([v.index for v in f.verts], "Skin")
    bm.free()
    bpy.data.objects.remove(obj)
    bpy.data.meshes.remove(mesh)
    bpy.data.meshes.remove(done)
    return part


# ---------------------------------------------------------------- to Blender

def without_twists(part):
    """Cuts the faces that are not convex into triangles. Unity throws a face away if its edges cross."""
    def way(*corners):
        a, b, c = (part.v[i] for i in corners)
        return np.cross(b - a, c - a)

    out = Part()
    out.v, out.group, out.keys = part.v, part.group, part.keys
    for f, mat, uv in zip(part.f, part.mat, part.uv):
        turns = [way(f[k - 1], f[k], f[(k + 1) % len(f)]) for k in range(len(f))]
        whole = np.sum(turns, axis=0)
        if len(f) == 3 or all(one @ whole > 0 for one in turns):
            out.face(f, mat, uv)
            continue
        print("cut", mat, np.round(np.mean([part.v[i] for i in f], axis=0), 3))
        # From the corner that gives the best of the worst triangles.
        count = len(f)
        start = max(range(count), key=lambda s: min(way(f[s], f[(s + k) % count], f[(s + k + 1) % count]) @ whole for k in range(1, count - 1)))
        for k in range(1, count - 1):
            pick = [start, (start + k) % count, (start + k + 1) % count]
            out.face([f[i] for i in pick], mat, [uv[i] for i in pick] if uv else None)
    return out


def to_object(part, name, materials):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(p) for p in part.v], [], part.f)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    used = [m for m in materials if m in set(part.mat)]
    for m in used:
        mesh.materials.append(materials[m])
    mesh.polygons.foreach_set("material_index", [used.index(m) for m in part.mat])
    mesh.polygons.foreach_set("use_smooth", [True] * len(part.f))
    for group in sorted(set(part.group)):
        obj.vertex_groups.new(name=group).add([i for i, g in enumerate(part.group) if g == group], 1, "REPLACE")
    if part.keys:
        obj.shape_key_add(name="Basis", from_mix=False)
        base = np.array(part.v)
        # Some characters have one more, for their hair under a hat.
        for key in (*KEYS, *sorted(set(part.keys) - set(KEYS))):
            block = obj.shape_key_add(name=key, from_mix=False)
            co = base.copy()
            for i, p in part.keys.get(key, {}).items():
                co[i] = p
            block.data.foreach_set("co", co.ravel())
            block.value = 0
    mesh.update()
    return obj
