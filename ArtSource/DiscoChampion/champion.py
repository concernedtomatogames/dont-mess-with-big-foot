"""The shapes of the Disco Champion: curls with a sweatband, sideburns, a satin jacket, a huge shirt collar and bell-bottoms.

He is made on the body that every human character shares, read from BodyTemplate.blend because it was edited by hand. Parts of the
head are measured from the chin, like in body_template.py. He faces -Y and his left side is +X.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Adventurer")]
import adventurer as base  # noqa: E402
import body_template as body  # noqa: E402
from adventurer import ARM, garment, is_hand, reach  # noqa: E402
from body_template import CHIN, HEAD_MID, MOUTH, MOUTH_OPEN, Part, face_y, head_level, on_head, smooth, spline, without_twists  # noqa: E402

TEMPLATE = os.path.abspath(os.path.join(HERE, "../../Assets/Meshes/Characters/Photographer/BodyTemplate.blend"))
MOUTH_RINGS, MOUTH_POINTS = 8, 20       # how head_part() makes the mouth: its last points, and one more at the back


def template_body():
    """Everything of the template below the head, as it is in its file."""
    with bpy.data.libraries.load(TEMPLATE) as (there, here):
        here.objects = [name for name in there.objects if name == "BodyTemplate"]
    obj = here.objects[0]
    names = {g.index: g.name[len("Part_"):] for g in obj.vertex_groups if g.name.startswith("Part_")}
    whole = Part()
    for v in obj.data.vertices:
        whole.vert(v.co, next(names[g.group] for g in v.groups if g.group in names))
    for f in obj.data.polygons:
        if whole.group[f.vertices[0]] not in ("Head", "Jaw", "Eye_L", "Eye_R"):
            whole.face(f.vertices, "Skin")
    bpy.data.objects.remove(obj)
    return whole.without(lambda c, m: False)


# ---------------------------------------------------------------- face

def mouth(head, tall=(.0130, .0098, .0052, 0), deep=(-.0005, -.0042, -.0082, -.0040), smile=(.0035, .0135, .0030)):
    """Full lips: how tall and how far out they are, from the skin to the opening. Scared, the jaw falls.
    `smile` is for the closed mouth: how high its middle is, how much higher its corners are, and how much more on the left."""
    first = len(head.v) - MOUTH_RINGS * MOUTH_POINTS - 1
    cells = [(i, 0) for i in range(6)] + [(6, k) for k in range(4)] + [(i, 4) for i in range(6, 0, -1)] + [(0, k) for k in range(4, 0, -1)]
    wide = [.0085, .0060, .0026, 0, -.0025, .005, .008, -.004]
    tall = [*tall, -.0025, .005, .008, -.004]
    deep = [*deep, .005, .018, .045, .075]
    amount = [.35, .65, .92, 1, 1, .8, .2, 0]
    for n in range(MOUTH_RINGS):
        for m, (i, k) in enumerate(cells):
            u, w = i / 3 - 1, k / 2 - 1
            d = np.array([u * math.sqrt(1 - w * w / 2), w * math.sqrt(1 - u * u / 2)])
            one, how = first + n * MOUTH_POINTS + m, amount[n]
            x = d[0] * (MOUTH_OPEN[0] + wide[n])
            z = MOUTH[1] + d[1] * (MOUTH_OPEN[1] + tall[n]) + .003 * d[0] ** 2
            # The cupid's bow.
            z -= .0022 * math.exp(-(x / .007) ** 2) * (d[1] > .5) * (n < 3)
            p = np.array([x, float(face_y(x, z)) + deep[n], z])
            head.v[one] = p
            lip = tall[n] * d[1] * (n < 4)
            closed = MOUTH[1] - .004 + smile[0] + smile[1] * d[0] ** 2 + smile[2] * d[0] + lip
            head.key("MouthClosed", one, (x * (1 + .10 * how), p[1], z + (closed - z) * how))
            # Calm is a grin that shows the gap between his teeth.
            grin = MOUTH[1] + lip + (.016 if d[1] > 0 else -.004) * abs(d[1]) + .016 * d[0] ** 2 + .004 * d[0]
            head.key("Calm", one, (x * (1 + .22 * how), p[1] + .006 * d[0] ** 2 * how, z + (grin - z) * how))
            head.key("Fear", one, (x * (1 + .04 * how), p[1], z + how * (.012 * max(d[1], 0) - .019 * max(-d[1], 0) - .006 * d[0] ** 2)))
    # The chin goes down with the lower lip.
    for i, p in enumerate(head.v[:first]):
        low = float(smooth(.052, .020, p[2]) * smooth(.05, -.10, p[1])) * math.exp(-(p[0] / .115) ** 2)
        if low > .01 and i not in head.keys.get("Fear", {}):
            head.key("Fear", i, p - (0, 0, .018 * low))
    return head


def teeth_and_tongue(gap=.050):
    """His front teeth don't touch."""
    part = Part()
    y0 = float(face_y(0, MOUTH[1])) + .011

    def strip(xs, z0, z1, group):
        rows = []
        for n, x in enumerate(xs):
            px, py = .046 * math.sin(x * 1.2) / math.sin(1.2), y0 + .021 * (1 - math.cos(x * 1.2))
            end = z1 + (z0 - z1) * (.07 if n == 0 and len(xs) < 7 else 0)
            rows.append([part.vert((px, py, z0), group), part.vert((px, py - .0005, end), group),
                         part.vert((px * .88, py + .006, end), group), part.vert((px * .88, py + .006, z0), group)])
        way = 1 if (z0 < z1) == (xs[-1] > xs[0]) else -1
        for a, b in zip(rows, rows[1:]):
            for n in range(3):
                part.face((a[n], b[n], b[n + 1], a[n + 1])[::way], "Teeth")
        part.face(rows[0][::way], "Teeth")
        part.face(rows[-1][::-way], "Teeth")

    for side in (1, -1):
        strip([side * x for x in (gap, .16, .33, .55, .78, 1)], .0840, .0585, "Head")
    strip(np.linspace(-1, 1, 9), .0300, .0400, "Jaw")
    part.add(body.rounded_box((0, y0 + .036, .0375), (.027, .027, .0075), 3, 2.4, None, "Tongue", "Jaw"))
    for i, p in enumerate(part.v):
        if part.group[i] == "Jaw":
            part.key("Fear", i, p - (0, 0, .018))
    return part


def nose():
    """Wide and round, with its wings at the sides."""
    def shape(p, q):
        t = (1 - p[2]) / 2
        wing = float(smooth(.35, .85, t))
        ball = math.exp(-((t - .74) / .24) ** 2)
        return np.array([q[0] * (.50 + .16 * t + .34 * wing), q[1] * (.50 + .32 * t) - .013 * ball * (1 - min(abs(p[0]), 1) ** 2 * .7), q[2]])
    y = float(face_y(0, .175))
    return body.rounded_box((0, y + .004, .172), (.0530, .044, .0530), (8, 5, 7), 3.6, shape, "Nose", open_back=True)


def brow(side):
    """A thick eyebrow with an arch. Calm, he raises the left one."""
    part = body.rounded_box((0, 0, 0), (.0545, .0125, .0170), (10, 2, 4), 3.0, None, "Brow", open_back=True)
    for i, q in enumerate(part.v):
        u = q[0] / .0560
        x = .0915 + q[0]
        z = .2815 + q[2] * (1 - .22 * u) - .0100 * (u - .05) ** 2 - .001 * u
        part.v[i] = np.array([x, float(face_y(x, z)) + q[1] + .001, z])
    part.uv = [[(part.v[i][2] - part.v[i][0] * .35, part.v[i][0]) for i in f] for f in part.f]
    for i, p in enumerate(part.v):
        inner, outer = 1 - float(smooth(.03, .13, p[0])), float(smooth(.05, .12, p[0]))

        def moved(up):
            return p[0], p[1] + float(face_y(p[0], p[2] + up)) - float(face_y(p[0], p[2])), p[2] + up
        part.key("Fear", i, moved(.008 + .026 * inner - .004 * outer))
        part.key("Calm", i, moved(.012 + .006 * outer if side > 0 else -.005))
    return part if side > 0 else part.mirrored()


def slimmer(part):
    """A jaw that is narrower than the Adventurer's. The eyes, and everything around them, stay where the skeleton has them."""
    def moved(p):
        low = float(smooth(.135, -.01, p[2]))
        return np.array([p[0] * (1 - .115 * low), p[1] - .007 * low * float(smooth(.02, -.12, p[1])), p[2]])
    old = list(part.v)
    part.v = [moved(p) for p in old]
    for name, keyed in part.keys.items():
        for i in keyed:
            keyed[i] = keyed[i] + part.v[i] - old[i]
    return part


# ---------------------------------------------------------------- hair

def hairline(y):
    """Above this height there is hair. In front it is under the sweatband."""
    return np.interp(y, [-.16, -.125, -.10, -.06, -.02, .040, .062, .17], [.352, .340, .315, .262, .236, .232, .135, .085])


def band_height(y):
    """The middle of the sweatband, a little lower at the back."""
    return .353 - .030 * smooth(-.06, .16, y)


def outwards(p):
    p = np.asarray(p, dtype=float)
    steps = np.vstack([p + d for d in np.eye(3) * 1e-4] + [p - d for d in np.eye(3) * 1e-4])
    level = head_level(steps)
    n = level[:3] - level[3:]
    return n / np.linalg.norm(n)


def ring_on_head(z_of, count, away):
    """Points around the head at a height that depends on y."""
    a = np.linspace(0, 2 * math.pi, count, endpoint=False)
    way = np.stack([np.sin(a), -np.cos(a), np.zeros(count)], 1)

    def at(far):
        p = way * far[:, None]
        p[:, 2] = z_of(p[:, 1])
        return p
    low, high = np.full(count, .02), np.full(count, .4)
    for _ in range(30):
        m = (low + high) / 2
        inside = head_level(at(m)) < 1
        low, high = np.where(inside, m, low), np.where(inside, high, m)
    return at(low) + way * away


def scalp():
    """The hair below the curls. From far away it is all of his hair, so it is almost as big as they are."""
    def thick(p):
        gap = p[2] - band_height(p[1])
        return .008 + .016 * float(smooth(.018, .045, gap)) + .009 * float(smooth(-.016, -.040, gap))
    return shell(lambda y: hairline(y) - .004, thick, 26, 11, "Scalp")


def shell(line, thick, around, down, mat):
    """Hair as one surface over the head, down to the height line(y), where its edge goes in. thick(p) is in meters."""
    part = Part()
    a = np.linspace(0, 2 * math.pi, around, endpoint=False)

    def at(angle):
        return on_head(HEAD_MID + np.stack([np.sin(a) * np.sin(angle), -np.cos(a) * np.sin(angle), np.cos(angle)], 1))
    low, high = np.full(around, .1), np.full(around, 2.9)     # the angle from the top where the hair ends, on each side
    for _ in range(24):
        m = (low + high) / 2
        p = at(m)
        hairy = p[:, 2] > line(p[:, 1])
        low, high = np.where(hairy, m, low), np.where(hairy, high, m)
    pole = on_head(HEAD_MID + (0, 0, .1))[0]
    top = part.vert(pole + (0, 0, thick(pole)))
    last = None
    for n in range(1, down + 1):
        ring = [part.vert(p + outwards(p) * (-.004 if n == down else thick(p))) for p in at(low * n / down)]
        for m in range(around):
            o = (m + 1) % around
            part.face((top, ring[m], ring[o]) if last is None else (last[m], ring[m], ring[o], last[o]), mat)
        last = ring
    return part


def curl(place, out, size, spin, high, sides=8):
    """A coil of hair, seen as a round button. Its pattern coordinates start at its middle, where the paint makes the spiral."""
    part = Part()
    side = np.cross(out, (0, 0, 1) if abs(out[2]) < .9 else (0, 1, 0))
    side /= np.linalg.norm(side)
    up = np.cross(out, side)
    pole = part.vert(place + out * size * high)
    last = None
    for angle in (.85, 1.85):
        ring = []
        for a in np.linspace(0, 2 * math.pi, sides, endpoint=False) + spin:
            ring.append((part.vert(place + (side * math.cos(a) + up * math.sin(a)) * size * math.sin(angle) + out * size * high * math.cos(angle)),
                         (math.cos(a) * angle * size, math.sin(a) * angle * size)))
        for m in range(sides):
            a, b = ring[m], ring[(m + 1) % sides]
            if last is None:
                part.face((pole, a[0], b[0]), "Curl", [(0, 0), a[1], b[1]])
            else:
                c, d = last[m], last[(m + 1) % sides]
                part.face((c[0], a[0], b[0], d[0]), "Curl", [c[1], a[1], b[1], d[1]])
        last = ring
    # The faces have to look out.
    f = part.f[0]
    if np.dot(np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]), out) < 0:
        part.f = [tuple(reversed(f)) for f in part.f]
        part.uv = [uv[::-1] for uv in part.uv]
    return part


def curls():
    """Curls all over, one next to the other. The sweatband presses the ones around it."""
    rng = np.random.default_rng(11)
    ways = rng.normal(size=(9000, 3))
    ways /= np.linalg.norm(ways, axis=1, keepdims=True)
    places = on_head(HEAD_MID + ways * .2)
    places = places[places[:, 2] > hairline(places[:, 1]) + .010]
    # The rows along the sweatband come first, so that they follow it.
    gaps = places[:, 2] - band_height(places[:, 1])
    order = sorted(range(len(places)), key=lambda n: (not (.030 < gaps[n] < .034 or -.034 < gaps[n] < -.030), n))
    chosen, part = [], Part()
    for p, gap in ((places[n], gaps[n]) for n in order):
        if -.030 < gap < .030 or math.hypot((p[1] - .016) / .056, (p[2] - .165) / .078) < 1:     # the sweatband, and his ears
            continue
        above = gap > 0
        space = .0360 if above else .0325
        if chosen and (((np.array(chosen) - p) ** 2).sum(axis=1) < space ** 2).any():
            continue
        chosen.append(p)
        size = (.0315 if above else .0295) * rng.uniform(.88, 1.14)
        out = outwards(p) + rng.normal(size=3) * .13
        out /= np.linalg.norm(out)
        away = .008 + .011 * float(smooth(.035, .09, gap)) if above else .005
        part.add(curl(p + outwards(p) * away, out, size, rng.uniform(0, 6.28), rng.uniform(.72, .95)))
    print("curls", len(chosen))
    return part


def sideburn():
    """Long, and wider at the bottom, in front of his left ear."""
    part = Part()
    rows, across = np.linspace(.335, .082, 9), 6
    grid = []
    for n, z in enumerate(rows):
        t = n / (len(rows) - 1)
        front = np.interp(t, [0, .40, .75, 1], [-.090, -.082, -.104, -.120])
        back = np.interp(t, [0, .45, .8, 1], [-.022, -.030, -.030, -.040])
        line = []
        for m in range(across):
            s = m / (across - 1)
            y = front + (back - front) * s
            height = z + .012 * s * t
            p = on_head([(.2, y, height)])[0]
            p = on_head([(p[0], y * p[0] / .158, height)])[0]
            edge = min(s, 1 - s) * 2
            lump = .0095 * min(edge * 2.2, 1) ** .5 * (1 if 0 < n < len(rows) - 1 else .1) - .0015
            line.append(part.vert(p + outwards(p) * lump))
        grid.append(line)
    for a, b in zip(grid, grid[1:]):
        for m in range(across - 1):
            f = (a[m], b[m], b[m + 1], a[m + 1])
            part.face(f, "Burn", [(part.v[i][1], part.v[i][2]) for i in f])
    f = part.f[len(part.f) // 2]
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]])[0] < 0:
        part.f = [tuple(reversed(f)) for f in part.f]
        part.uv = [uv[::-1] for uv in part.uv]
    return part


def sweatband():
    part, count = Part(), 36
    profile = ((-.0200, .004), (-.0195, .0165), (-.0100, .0205), (.0100, .0205), (.0195, .0165), (.0200, .004))
    rings = [ring_on_head(lambda y, dz=dz: band_height(y) + dz, count, away) for dz, away in profile]
    ids = [[part.vert(p) for p in ring] for ring in rings]
    steps = np.linalg.norm(rings[2] - np.roll(rings[2], -1, axis=0), axis=1)
    along = np.concatenate([[0], np.cumsum(steps)])
    for n in range(len(ids) - 1):
        for m in range(count):
            o = (m + 1) % count
            part.face((ids[n][m], ids[n][o], ids[n + 1][o], ids[n + 1][m]), "Band",
                      [(along[m], profile[n][0]), (along[m + 1], profile[n][0]), (along[m + 1], profile[n + 1][0]), (along[m], profile[n + 1][0])])
    return part


def head():
    skin = mouth(Part().add(body.head_part()))     # not without(), which gives the points another order
    skin = skin.without(lambda c, m: m == "Skin" and c[2] > hairline(c[1]) + .034)
    whole = Part().add(skin).add(nose()).add(teeth_and_tongue())
    ear, burn = body.ear_part(), sideburn()
    for one in (ear, ear.mirrored(), burn, burn.mirrored(), brow(1), brow(-1), scalp(), curls(), sweatband()):
        whole.add(one)
    slimmer(whole)
    eye = body.sphere_front((body.EYE[0], body.EYE_Y, body.EYE[1]), body.EYE_BALL, [.26, .50, .72, .94, 1.15], 20, "Eye_L")
    whole.add(eye).add(eye.mirrored())
    return Part().add(whole, (0, 0, CHIN))


# ---------------------------------------------------------------- clothes

OPEN_LOW, OPEN_HIGH, OPEN_WIDE = .955, 1.110, .062     # the jacket is unzipped down to here


def opening(z):
    """Half the width of the open part of the jacket."""
    return OPEN_WIDE * np.clip((z - OPEN_LOW) / (OPEN_HIGH - OPEN_LOW), 0, 1)


def jacket(skin):
    """Short, with air inside above its ribbed waist and its cuffs."""
    def keep(c):
        return c[2] > .655 and c[2] < 1.112 and not is_hand(c) or (abs(c[0]) > .2 and c[2] > .5 and not is_hand(c))

    def thick(p):
        if abs(p[0]) > .19:
            r = reach(p)
            puff = float(smooth(ARM - .16, ARM - .06, r)) * (1 - float(smooth(ARM - .050, ARM - .026, r)))
            return .0125 + .0100 * puff - .003 * float(smooth(ARM - .050, ARM - .026, r))
        puff = float(smooth(.88, .745, p[2]) * smooth(.690, .722, p[2]))
        inside = float(smooth(-.012, .008, opening(p[2]) - abs(p[0]))) * (p[1] < 0) * (p[2] > OPEN_LOW)
        return (.0125 + .0125 * puff) * (1 - inside) + .0035 * inside
    return garment(skin, keep, "Jacket", thick)


def shirt(skin):
    return garment(skin, lambda c: 1.03 < c[2] < 1.150 and abs(c[0]) < .11 and c[1] < .02, "Shirt", lambda p: .005 if abs(p[0]) > .04 or p[1] > 0 else .0015)


def collar(cloth):
    """His left half of the collar: a long point that lies over the jacket, almost to the shoulder."""
    tree = BVHTree.FromPolygons([Vector(p) for p in cloth.v], cloth.f)
    inner = [(.026, -.070, 1.112), (.048, -.058, 1.144), (.069, -.022, 1.176), (.074, .020, 1.190), (.052, .068, 1.198), (0, .088, 1.200)]
    outer = [(.138, -.128, .958), (.157, -.106, 1.038), (.178, -.048, 1.088), (.160, .034, 1.114), (.090, .102, 1.110), (0, .124, 1.106)]
    across, down = 14, 6
    a, b = spline(inner, across), spline(outer, across)
    top = np.zeros((across, down, 3))
    for i in range(across):
        for j in range(down):
            t = j / (down - 1)
            p = a[i] * (1 - t) + b[i] * t
            away = np.array([p[0], p[1] - .012, 0])
            away /= max(np.linalg.norm(away), 1e-6)
            p = p + (away * .014 + np.array([0, 0, .020])) * math.sin(math.pi * min(t * 1.25, 1)) * (.35 + .65 * float(smooth(0, 3, i)))
            for _ in range(3):
                near, normal, _, _ = tree.find_nearest(Vector(p))
                gap = (Vector(p) - near).dot(normal)
                if t > .3 and gap < .010:
                    p = p + np.array(normal) * (.010 - gap)
            top[i, j] = p
    du, dv = np.gradient(top, axis=0), np.gradient(top, axis=1)
    n = np.cross(dv, du)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    if n[across // 2, down // 2] @ (top[across // 2, down // 2] - (0, 0, 1.0)) < 0:
        n = -n
    n[-1, :, 0] = 0     # both halves meet at the back
    half, part = .0040, Part()
    up = [[part.vert(top[i, j] + n[i, j] * half * (1 if 0 < j < down - 1 and i > 0 else .5), "Body") for j in range(down)] for i in range(across)]
    lo = [[part.vert(top[i, j] - n[i, j] * half, "Body") for j in range(down)] for i in range(across)]
    # Measured from the edges, because the paint follows them.
    front = np.linalg.norm(top - top[:1], axis=2)
    edge = np.linalg.norm(top - top[:, -1:], axis=2)

    def uv(i, j):
        return front[i, j], edge[i, j]

    for i in range(across - 1):
        for j in range(down - 1):
            q = ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))
            part.face([up[x][y] for x, y in q][::-1], "Collar", [uv(*c) for c in q][::-1])
            part.face([lo[x][y] for x, y in q], "Collar", [uv(*c) for c in q])
    rim = [(i, 0) for i in range(across)] + [(across - 1, j) for j in range(1, down)] + \
          [(i, down - 1) for i in range(across - 2, -1, -1)] + [(0, j) for j in range(down - 2, 0, -1)]
    for c, d in zip(rim, rim[1:] + rim[:1]):
        if c[0] == d[0] == across - 1:
            continue
        part.face((lo[d[0]][d[1]], lo[c[0]][c[1]], up[c[0]][c[1]], up[d[0]][d[1]]), "Collar", [uv(*d), uv(*c), uv(*c), uv(*d)])
    return part


class Chest:
    """Finds the front of his clothes."""

    def __init__(self, *cloths):
        self.trees = [BVHTree.FromPolygons([Vector(p) for p in cloth.v], cloth.f) for cloth in cloths]

    def at(self, x, z, away=0.0):
        hits = [tree.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0] for tree in self.trees]
        return np.array([x, min(hit.y for hit in hits if hit) - away, z])


def ribbon(line, half, high, mat, chest, sides=(1, -1)):
    """A band on his chest along points (x, z), `high` above the cloth, closed at its edges."""
    part, rows, length = Part(), [], 0
    line = np.array(line, dtype=float)
    way = np.gradient(line, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    for n, ((x, z), (dx, dz)) in enumerate(zip(line, way)):
        length += np.linalg.norm(line[n] - line[n - 1]) if n else 0
        row = []
        for s, away in ((-1, -.002), (-1, high), (1, high), (1, -.002)):
            row.append((part.vert(chest.at(x - dz * half * s, z + dx * half * s, away), "Body"), (half * s, length)))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for m in range(3):
            q = (a[m], b[m], b[m + 1], a[m + 1])
            part.face([one[0] for one in q], mat, [one[1] for one in q])
    f = part.f[1]
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]])[1] > 0:
        part.f = [tuple(reversed(f)) for f in part.f]
        part.uv = [uv[::-1] for uv in part.uv]
    return part


def zip_and_medal(chest):
    part = Part()
    low = [(0, z) for z in np.linspace(.668, OPEN_LOW, 8)]
    part.add(ribbon(low, .0075, .0030, "Zip", chest))
    for side in (1, -1):
        part.add(ribbon([(side * float(opening(z)), z) for z in np.linspace(OPEN_LOW, OPEN_HIGH, 6)], .0055, .0035, "Zip", chest))
    # The ribbon comes from under the collar and the medal hangs below the end of the zip.
    for side in (1, -1):
        part.add(ribbon([(side * x, z) for x, z in ((.062, 1.090), (.050, 1.040), (.034, .985), (.018, .930), (.006, .892))], .0095, .0055, "Ribbon", chest))
    center, radius, count = chest.at(0, .862, .0075), .0350, 20
    last, pole = None, None
    for r, y in ((1.0, .007), (1.0, -.002), (.86, -.0045), (.78, -.0015), (0, -.0015)):
        ring = [part.vert(center + (math.sin(a) * r * radius, y, math.cos(a) * r * radius), "Body")
                for a in np.linspace(0, 2 * math.pi, count, endpoint=False)] if r else [part.vert(center + (0, y, 0), "Body")]
        if last:
            for m in range(count):
                o = (m + 1) % count
                f = (last[m], last[o], ring[o], ring[m]) if r else (last[m], last[o], ring[0])
                f = f[::-1]
                part.face(f, "Medal", [(part.v[i][0] - center[0], part.v[i][2] - center[2]) for i in f])
        last = ring
    return part


def trousers(skin):
    """Tight to the knee, and then like two bells."""
    def keep(c):
        return .112 < c[2] < .69 and abs(c[0]) < .19

    own = len(skin.without(lambda c, m: not keep(c)).v)
    cloth = garment(skin, keep, "Pants", lambda p: .0085 + .003 * float(smooth(.45, .36, p[2])))
    for i, p in enumerate(cloth.v):
        t = float(np.clip((.375 - p[2]) / (.375 - .105), 0, 1)) ** 1.35
        if t <= 0:
            continue
        side = 1 if p[0] > 0 else -1
        middle = np.array([np.interp(p[2], [.085, .345], [.086, .080]), np.interp(p[2], [.085, .345], [.012, -.004])])
        q = np.array([abs(p[0]), p[1]]) - middle
        a = math.atan2(q[1], q[0])
        fold = 1 + .055 * t * math.cos(5 * a + .6)
        inside = i >= own and p[2] < .3
        q = q * (1 + np.array([1.22, 1.50]) * t) * fold * (.97 if inside else 1)
        x = max(middle[0] + .040 * t + q[0], .007)
        cloth.v[i] = np.array([side * x, middle[1] - .004 * t + q[1], p[2] - .072 * t + (.045 if inside else 0) + .006 * t * math.cos(a)])
    return cloth


def champion():
    skin = template_body()
    coat, under = jacket(skin), shirt(skin)
    one = collar(coat)
    wear = [coat, under, trousers(skin), base.boots(skin), Part().add(one).add(one.mirrored()).welded(), zip_and_medal(Chest(coat, under))]
    bare = skin.without(lambda c, m: c[2] > 1.312 or not (c[2] > 1.135 or is_hand(c) or (abs(c[0]) > .3 and reach(c) > ARM - .05)))
    whole = head()
    for part in (bare, *wear):
        whole.add(part)
    return without_twists(whole)
