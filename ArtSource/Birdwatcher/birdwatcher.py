"""The Birdwatcher of GDD.md: a retired teacher of about 70, made on the body of BodyTemplateFemale.blend. Meters, Z up, she faces
-Y and her left is +X. The head is measured from the chin until the end."""
import functools
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Adventurer")]

import adventurer as man  # noqa: E402
import body_template as body  # noqa: E402
import female_template as female  # noqa: E402
from body_template import CHIN, EYE, HEAD_MID, Part, face_y, on_head, smooth, spline  # noqa: E402


def unit(v):
    return np.asarray(v, dtype=float) / np.linalg.norm(v)


def warp(part, move):
    """Moves the points of a part, and the expressions with them."""
    part.v = list(move(np.array(part.v)))
    for moved in part.keys.values():
        places = list(moved)
        for i, p in zip(places, move(np.array([moved[i] for i in places]))):
            moved[i] = p
    return part


def from_blend(path):
    """Her body without the head, as it is in the file, so changes made there by hand arrive here."""
    with bpy.data.libraries.load(path) as (there, here):
        here.meshes = list(there.meshes)
        here.objects = list(there.objects)
    obj = next(o for o in here.objects if o.type == "MESH")
    names = {g.index: g.name[5:] for g in obj.vertex_groups if g.name.startswith("Part_")}
    tags = [next(names[g.group] for g in v.groups if g.group in names) for v in obj.data.vertices]
    part, new = Part(), {}
    for f in obj.data.polygons:
        if any(tags[i] in ("Head", "Jaw", "Eye_L", "Eye_R") for i in f.vertices):
            continue
        for i in f.vertices:
            if i not in new:
                new[i] = part.vert(obj.data.vertices[i].co, tags[i])
        part.face([new[i] for i in f.vertices], "Skin")
    for o in here.objects:
        bpy.data.objects.remove(o)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    return part


def more_rows(part):
    """Cuts every face in two across its height, for cloth with many folds one above the other."""
    out = Part()
    out.v, out.group = list(part.v), list(part.group)
    cut = {}

    def middle(a, b):
        """The point in the middle of an edge that goes up, or none."""
        key = (min(a, b), max(a, b))
        if key not in cut:
            way = part.v[b] - part.v[a]
            cut[key] = out.vert((part.v[a] + part.v[b]) / 2, part.group[a]) if abs(way[2]) > .8 * np.linalg.norm(way) else None
        return cut[key]

    for f in part.f:
        mid = [middle(a, b) for a, b in zip(f, f[1:] + f[:1])]
        if len(f) == 4 and [m is None for m in mid] in ([True, False] * 2, [False, True] * 2):
            k = 0 if mid[0] is not None else 1
            a, b, c, d = f[k:] + f[:k]
            ab, cd = mid[k], mid[(k + 2) % 4]
            out.face((a, ab, cd, d), "Skin")
            out.face((ab, b, c, cd), "Skin")
        else:
            out.face([i for pair in zip(f, mid) for i in pair if i is not None], "Skin")
    return out


def turned(profile, start, way, sides, mats, group):
    """A round thing: (radius, distance along way) from one end to the other, and a material for each step."""
    way = unit(way)
    a = unit(np.cross(way, (0, 1, 0) if abs(way[1]) < .8 else (1, 0, 0)))
    b = np.cross(way, a)
    part, last = Part(), None
    for n, (r, d) in enumerate(profile):
        middle = np.array(start) + way * d
        ring = [part.vert(middle, group)] if r < 1e-5 else [
            part.vert(middle + (a * math.cos(t) + b * math.sin(t)) * r, group) for t in np.linspace(0, 2 * math.pi, sides, endpoint=False)]
        if last:
            for m in range(sides):
                o = (m + 1) % sides
                f = (last[0], ring[o], ring[m]) if len(last) == 1 else (last[m], last[o], ring[0]) if len(ring) == 1 else \
                    (last[m], last[o], ring[o], ring[m])
                part.face(f, mats[n - 1])
        last = ring
    return part


# ---------------------------------------------------------------- hair

def under_hair(c, m, margin=0.0):
    """Like the one of the Adventurer, but it covers the ears, so she doesn't need them."""
    line = np.interp(c[1], [-.16, -.125, -.10, -.06, -.045, -.02, .05, .17], [.415, .385, .315, .215, .120, .100, .090, .072])
    return m == "Skin" and c[2] > line + margin and not (c[1] < -.13 and c[2] < .380 + margin)


def curls():
    """Where the curls of the cloud are on the head, which way they look and how big they are."""
    made = []
    for n in range(230):
        z = 1 - 2 * (n + .5) / 230
        a = n * math.pi * (3 - 5 ** .5)
        d = np.array([math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z])
        p = on_head(HEAD_MID + d * .2)[0]
        size = .047 + .007 * math.sin(n * 2.4)
        if p[2] > .07 and all(np.linalg.norm(p - q) > .80 * (size + s) for q, _, s in made):
            made.append((p, d, size))
    return made


CURLS = curls()
SPOTS = np.array([p for p, _, _ in CURLS])
SIZES = np.array([s for _, _, s in CURLS])


TURNS, TILTS = 720, 360      # every half a degree


@functools.lru_cache(maxsize=None)
def head_size():
    """How far the head's surface is from its middle in every direction. Painting asks for millions of points."""
    turn, tilt = np.meshgrid(np.linspace(-math.pi, math.pi, TURNS + 1), np.linspace(0, math.pi, TILTS + 1), indexing="ij")
    ways = np.stack([np.cos(turn) * np.sin(tilt), np.sin(turn) * np.sin(tilt), np.cos(tilt)], 2).reshape(-1, 3)
    return np.linalg.norm(on_head(HEAD_MID + ways * .2) - HEAD_MID, axis=1).reshape(turn.shape)


def onto_head(p):
    """The same as on_head, from the table: less than a millimeter away from it."""
    d = p - HEAD_MID
    d = d / np.linalg.norm(d, axis=1, keepdims=True)
    a = (np.arctan2(d[:, 1], d[:, 0]) / (2 * math.pi) + .5) * TURNS
    b = np.arccos(np.clip(d[:, 2], -1, 1)) / math.pi * TILTS
    i, j = np.minimum(a.astype(int), TURNS - 1), np.minimum(b.astype(int), TILTS - 1)
    f, g, table = a - i, b - j, head_size()
    far = (table[i, j] * (1 - f) + table[i + 1, j] * f) * (1 - g) + (table[i, j + 1] * (1 - f) + table[i + 1, j + 1] * f) * g
    return HEAD_MID + d * far[:, None]


def nearest_curl(p):
    """For points near the head, the number of their curl and how far they are from its middle, from 0 to about 1."""
    on = onto_head(p)
    far = np.linalg.norm(on[:, None] - SPOTS[None], axis=2) / SIZES
    which = far.argmin(axis=1)
    return which, far[np.arange(len(on)), which]


def volume(p):
    """How far the cloud is from the head: wide at the sides, and low on top so that the hats fit."""
    d = p - HEAD_MID
    d = d / np.linalg.norm(d, axis=1, keepdims=True)
    side = np.abs(d[:, 0]) * smooth(.46, .30, p[:, 2])
    _, far = nearest_curl(p)
    bump = np.clip(1 - (far / 1.15) ** 2, 0, 1) ** .6
    base = .002 + .030 * side + .016 * np.maximum(d[:, 1], 0) + .004 * np.maximum(d[:, 2], 0)
    # Behind, the hats sit lower.
    behind = 1 - .62 * smooth(.315, .385, p[:, 2]) * smooth(.0, .10, p[:, 1])
    return (base + .043 * bump * (1 - .40 * smooth(.38, .44, p[:, 2]))) * behind


def cloud():
    """The curls as one soft surface. Their strands are painted, see paint.py."""
    part = body.head_part().without(lambda c, m: not under_hair(c, m))
    used = {(a, b) for f in part.f for a, b in zip(f, f[1:] + f[:1])}
    rim = {a for a, b in used if (b, a) not in used}
    p = np.array(part.v)
    out = p - HEAD_MID
    out[:, 2] *= .75
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    p = p + out * volume(p)[:, None]
    for i in rim:       # the edge goes in, and the locks around it hide its steps
        p[i] = HEAD_MID + (part.v[i] - HEAD_MID) * .985
    part.v, part.keys = list(p), {}
    part.mat = ["Cloud"] * len(part.f)
    return part


def tuft(at, out, along, size, way):
    """A lock at the hairline that leaves along the edge and curls up, with a pointed end."""
    b = np.cross(out, along) * way
    points = []
    for t in np.linspace(0, 1, 8):
        angle = -1.5 + t * math.radians(285)
        r = size * (1 - .62 * t)
        points.append(at + (along * math.cos(angle) + b * math.sin(angle)) * r + out * size * (-.25 + 1.0 * math.sin(math.pi * min(t * .8 + .1, 1))))
    return man.lock(points, [size * w for w in (.30, .60, .70, .68, .60, .42, 0)], size * .62, 10, "Silver", lambda p: out, 5, hollow=True)


def hair():
    whole = cloud()
    print("cloud", whole.triangles())
    # The hairline of her left side: from the middle of the forehead to the temple, down before the ear, and around the neck.
    line = [(.012, -.16, .408), (.062, -.16, .404), (.108, -.15, .380), (.142, -.125, .335), (.156, -.095, .275), (.161, -.066, .212),
            (.161, -.050, .152), (.158, -.015, .100), (.156, .045, .090), (.140, .110, .080), (.085, .165, .074), (.0, .170, .072)]
    places = spline(line, 12)
    for side in (1, -1):
        for n, q in enumerate(places[:-1] if side > 0 else places):
            if side < 0 and n == 0:
                q = np.array([.045, -.16, .400])
                continue
            q = on_head(q)[0]
            out = unit(q - HEAD_MID - (0, 0, .05 if n < 4 else 0))
            ahead = places[min(n + 1, len(places) - 1)] - places[max(n - 1, 0)]
            along = unit(ahead - out * (ahead @ out))
            size = .038 if n < 4 else .046 + .004 * (n % 2)
            flip = np.array([side, 1, 1.0])
            whole.add(tuft((q + out * .012) * flip, out * flip, along * flip, size, side * (1 if n % 3 else -1)))
    return whole


def feather():
    """A small blue one, stuck in the curls on her left. She hasn't noticed."""
    points = [(.165, -.030, .272), (.228, -.052, .306), (.271, -.064, .345), (.299, -.068, .390)]
    return man.lock(points, [.004, .012, .021, .024, .019, 0], .0035, 8, "Feather", lambda p: np.array([.45, -1.0, .1]), 4)


# ---------------------------------------------------------------- face

def nose():
    """Small and round."""
    def shape(p, q):
        t = (1 - p[2]) / 2
        return np.array([q[0] * (.62 + .38 * t), q[1] * (.55 + .45 * t) - .010 * t, q[2]])
    y = float(face_y(0, .17))
    return body.rounded_box((0, y + .004, .172), (.0285, .037, .0385), 5, 2.7, shape, "Nose", open_back=True)


def brow():
    """Thin and always raised, over the glasses."""
    part = body.rounded_box((0, 0, 0), (.040, .008, .0085), (8, 2, 3), 3.0, None, "Brow", open_back=True)
    for i, q in enumerate(part.v):
        u = q[0] / .040
        x = .096 + q[0]
        z = .324 + q[2] * (1 - .35 * u) - .015 * (u + .05) ** 2 + .004 * u
        part.v[i] = np.array([x, float(face_y(x, z)) + q[1], z])
    part.uv = [[(part.v[i][2] - part.v[i][0] * .35, part.v[i][0]) for i in f] for f in part.f]
    for i, p in enumerate(part.v):
        inner = 1 - float(smooth(.06, .13, p[0]))

        def moved(up):
            z = p[2] + up
            return p[0], p[1] + float(face_y(p[0], z)) - float(face_y(p[0], p[2])), z
        part.key("Fear", i, moved(.016 + .012 * inner))
        part.key("Calm", i, moved(-.006 - .006 * inner))
    return part


RIM = .0625         # the glasses, from the middle of the eye


def glasses():
    """Only frames: the game has no see-through material for a character."""
    def front(x):
        return float(face_y(min(abs(x), .138), EYE[1])) - .0175

    whole = Part()
    for side in (1, -1):
        rows = []
        for t in np.linspace(0, 2 * math.pi, 24, endpoint=False):
            row = []
            for s in np.linspace(0, 2 * math.pi, 5, endpoint=False):
                r = RIM + .0068 * math.cos(s)
                x = side * EYE[0] + r * math.cos(t)
                row.append(whole.vert((x, front(x) - .0068 * math.sin(s), EYE[1] + r * math.sin(t))))
            rows.append(row)
        for a, b in zip(rows, rows[1:] + rows[:1]):
            for m in range(5):
                o = (m + 1) % 5
                whole.face((a[m], b[m], b[o], a[o]), "Frame")
        # From the frame to behind the ear.
        x = EYE[0] + RIM
        points = [(side * (x - .002), front(x) + .001, .232), (side * .176, -.105, .232), (side * .181, -.040, .226), (side * .178, .020, .212)]
        whole.add(man.lock(points, [.0065, .006, .006, .005], .0045, 6, "Frame", lambda p: np.array([side, 0, 0]), 4))
    y = front(0)
    whole.add(man.lock([(-.037, y, .237), (-.014, y - .010, .249), (.014, y - .010, .249), (.037, y, .237)], [.006, .006, .006, .006], .0055, 7,
                       "Frame", lambda p: np.array([0, -1.0, 0]), 5))
    return whole


def head():
    skin = body.head_part().without(lambda c, m: under_hair(c, m, .018))
    whole = Part().add(skin, (0, 0, CHIN))
    warp(whole, female.face)
    eye = body.sphere_front((EYE[0], body.EYE_Y, EYE[1]), body.EYE_BALL, [.26, .50, .72, .94, 1.15], 20, "Eye_L")
    one = brow()
    # Her curls cover the ears, so she has none.
    for part in (eye, eye.mirrored(), nose(), body.teeth_and_tongue(), one, one.mirrored(), glasses(), hair(), feather()):
        whole.add(part, (0, 0, CHIN))
    return whole


# ---------------------------------------------------------------- clothes

def border(part):
    """The points on the edges of a piece of cloth, each with its two neighbors on the edge."""
    used = {(a, b) for f in part.f for a, b in zip(f, f[1:] + f[:1])}
    near = {}
    for a, b in used:
        if (b, a) not in used:
            near.setdefault(a, []).append(b)
            near.setdefault(b, []).append(a)
    return near


def smooth_border(part, tree, times=6):
    """A cut that follows the faces has steps. This takes them out and keeps the edge on the body."""
    near = border(part)
    for _ in range(times):
        moved = {i: part.v[i] * .4 + np.mean([part.v[k] for k in n], axis=0) * .6 for i, n in near.items()}
        for i, p in moved.items():
            part.v[i] = np.array(tree.find_nearest(Vector(p))[0])
    return part


def tree_of(part):
    return BVHTree.FromPolygons([Vector(p) for p in part.v], part.f)


def sleeve_uv(part):
    """Around the arm for everything further out than the neck. Without this the checks get long at the shoulder."""
    arm = unit(body.WRIST - body.SHOULDER)
    for n, f in enumerate(part.f):
        c = np.mean([part.v[i] for i in f], axis=0)
        if abs(c[0]) < .100:
            continue
        flip = np.array([1 if c[0] > 0 else -1, 1, 1.0])
        up = unit(np.cross([0, -1.0, 0], arm))
        ds = [part.v[i] * flip - body.SHOULDER for i in f]
        turn = [math.atan2(d @ up, -d[1]) for d in ds]
        turn = [a + 2 * math.pi * round((turn[0] - a) / (2 * math.pi)) for a in turn]
        part.uv[n] = [(a * .052, d @ arm) for a, d in zip(turn, ds)]
    return part

SEAM = .066         # from one seam of the vest to the next


def vest(skin):
    """Quilted and very warm, without sleeves."""
    cut = skin.without(lambda c, m: not (.655 < c[2] < 1.118 and abs(c[0]) < (.156 if c[2] > 1.03 else .140) and not (c[2] > 1.060 and c[1] < -.02 and abs(c[0]) < .030)))

    smooth_border(cut, tree_of(skin))

    def thick(p):
        puff = abs(math.sin((p[2] - .668) / SEAM * math.pi)) ** .62
        arm = float(smooth(.125, .150, abs(p[0]))) * float(smooth(.93, .98, p[2]))
        high = float(smooth(1.07, 1.12, p[2]))
        belly = math.exp(-((p[2] - .80) / .10) ** 2)
        return .015 + (.019 * puff + .003 * belly) * (1 - .75 * arm) * (1 - .6 * high)
    return man.garment(more_rows(cut), lambda c: True, "Quilt", thick)


def shirt(skin):
    def keep(c):
        return (abs(c[0]) > (.116 if c[2] < 1.04 else .134) and c[2] > .5 and not man.is_hand(c)) or (1.05 < c[2] < 1.150 and abs(c[0]) < .09 and c[1] < .0)

    def thick(p):
        if abs(p[0]) < .15:
            return .004
        far = man.reach(p)
        return .011 + .007 * float(smooth(man.ARM - .13, man.ARM - .07, far)) - .006 * float(smooth(man.ARM - .055, man.ARM - .03, far))
    return sleeve_uv(man.garment(skin, keep, "Check", thick))


def collar(cloth):
    """The collar of the shirt, over the vest."""
    tree = BVHTree.FromPolygons([Vector(p) for p in cloth.v], cloth.f)
    inner = [(.006, -.066, 1.118), (.034, -.056, 1.142), (.058, -.020, 1.166), (.062, .020, 1.176), (.044, .060, 1.182), (0, .076, 1.184)]
    outer = [(.052, -.120, 1.018), (.090, -.100, 1.058), (.116, -.040, 1.104), (.108, .028, 1.120), (.068, .090, 1.118), (0, .108, 1.112)]
    across, down = 11, 5
    a, b = spline(inner, across), spline(outer, across)
    top = np.zeros((across, down, 3))
    for i in range(across):
        for j in range(down):
            t = j / (down - 1)
            p = a[i] * (1 - t) + b[i] * t
            away = unit(np.array([p[0], p[1] - .012, 1e-6]))
            p = p + (away * .010 + np.array([0, 0, .014])) * math.sin(math.pi * min(t * 1.25, 1))
            for _ in range(4):
                near, normal, _, _ = tree.find_nearest(Vector(p))
                gap = (Vector(p) - near).dot(normal)
                if t > .2 and gap < .0105:
                    p = p + np.array(normal) * (.0105 - gap)
            top[i, j] = p
    top[-1, :, 0] = 0
    part = Part()
    n = np.cross(np.gradient(top, axis=1), np.gradient(top, axis=0))
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    if n[across // 2, down // 2] @ (top[across // 2, down // 2] - (0, 0, 1.0)) < 0:
        n = -n
    n[-1, :, 0] = 0
    up, low = ([[part.vert(top[i, j] + n[i, j] * h, "Body") for j in range(down)] for i in range(across)] for h in (.0035, -.0035))
    step = np.linalg.norm(b[1:] - b[:-1], axis=1).mean()

    def uv(*corners):
        return [(i * step, j * .020) for i, j in corners]
    for i in range(across - 1):
        for j in range(down - 1):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            part.face([up[x][y] for x, y in q[::-1]], "Collar", uv(*q[::-1]))
            part.face([low[x][y] for x, y in q], "Collar", uv(*q))
    edge = [(i, 0) for i in range(across)] + [(i, down - 1) for i in range(across - 1, -1, -1)] + [(0, j) for j in range(down - 2, 0, -1)]
    for c, d in zip(edge, edge[1:] + edge[:1]):
        if c[0] == d[0] == across - 1:
            continue
        part.face((low[d[0]][d[1]], low[c[0]][c[1]], up[c[0]][c[1]], up[d[0]][d[1]]), "Collar", uv(d, c, c, d))
    return Part().add(part).add(part.mirrored()).welded()


def trousers(skin):
    def thick(p):
        # They hang a little over the socks that hold them.
        return .010 + .016 * math.exp(-((p[2] - .395) / .045) ** 2) - .007 * float(smooth(.365, .345, p[2]))
    return man.garment(skin, lambda c: .300 < c[2] < .69 and abs(c[0]) < .21 and c[1] > -.12, "Olive", thick)


def socks(skin):
    cut = skin.without(lambda c, m: not (.095 < c[2] < .352 and abs(c[0]) < .21))
    tree = tree_of(skin)
    for i in border(cut):
        if cut.v[i][2] > .25:
            # A level edge, where the trousers go in.
            cut.v[i] = np.array(tree.find_nearest(Vector((cut.v[i][0], cut.v[i][1], .345)))[0]) * (1, 1, 0) + (0, 0, .345)
    return man.garment(cut, lambda c: True, "Sock",
                       lambda p: .0095 + .008 * float(smooth(.285, .300, p[2])) + .005 * math.exp(-((p[2] - .135) / .02) ** 2))


def boots(skin):
    boot = man.garment(skin, lambda c: c[2] < .122 and abs(c[0]) < .25, "Boot",
                       lambda p: .011 + .006 * float(smooth(-.08, -.14, p[1])) + .004 * float(smooth(.09, .12, p[2])))
    for i, p in enumerate(boot.v):
        boot.v[i] = np.array([p[0], p[1], max(p[2], 0.0)])
    for n, f in enumerate(boot.f):
        if np.mean([boot.v[i][2] for i in f]) < .006:
            boot.mat[n] = "Sole"
    return boot


def binoculars(*under):
    """Old and heavy, hanging from her neck."""
    everything = Part()
    for one in under:
        everything.add(one)
    tree = BVHTree.FromPolygons([Vector(p) for p in everything.v], everything.f)
    front = min(tree.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0][1] for x in (-.03, .03) for z in (.86, .90, .94))
    whole = Part()
    lean = np.array([0, -.10, -1.0])
    for side in (1, -1):
        top = np.array([side * .031, front - .024, .962])
        whole.add(turned([(0, -.002), (.0135, -.002), (.0165, .004), (.0165, .016), (.0120, .019), (.0125, .034), (.0200, .040), (.0215, .060),
                          (.0260, .092), (.0275, .094), (.0275, .108), (.0235, .108), (.0220, .100), (0, .100)], top, lean, 8,
                         ["Glass", "Metal", "Leather", "Metal", "Metal", "Metal", "Leather", "Leather", "Metal", "Metal", "Metal", "Metal", "Glass"], "Body"))
    middle = np.array([0, front - .026, .962])
    for z, half in ((-.050, .0055), (-.024, .0045)):
        whole.add(body.rounded_box(middle + np.array([0, .003, z]), (.022, .007, half), (2, 2, 2), 4, None, "Metal", "Body"))
    whole.add(turned([(0, -.002), (.0075, -.002), (.0075, .012), (.005, .014), (.005, .050), (0, .050)], middle + (0, .002, -.014), lean, 6, ["Metal"] * 5, "Body"))
    # The strap goes up on both sides and under the collar.
    for side in (1, -1):
        points = [(side * .046, front - .022, .938), (side * .058, front + .004, .985), (side * .070, -.100, 1.040), (side * .078, -.070, 1.088), (side * .070, -.020, 1.120)]
        line = spline(points, 9)
        ways = []
        for k in range(2, len(line)):
            near, normal, _, _ = tree.find_nearest(Vector(line[k]))
            line[k] = np.array(near) + np.array(normal) * .0035
        whole.add(man.lock(list(line), [.0065] * 4, .0028, 13, "Leather", lambda p: np.array(tree.find_nearest(Vector(p))[1]), 4, group="Body"))
    return whole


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


def birdwatcher():
    skin = from_blend(female.FEMALE)
    quilt = vest(skin)
    parts = {"vest": quilt, "shirt": shirt(skin), "collar": collar(quilt), "trousers": trousers(skin), "socks": socks(skin), "boots": boots(skin)}
    parts["binoculars"] = binoculars(quilt)
    # What the clothes cover is left out: only the neck and the hands stay.
    parts["skin"] = skin.without(lambda c, m: c[2] > 1.312 or not (c[2] > 1.130 or man.is_hand(c) or (abs(c[0]) > .3 and man.reach(c) > man.ARM - .03)))
    whole = head()
    print("head", whole.triangles(), {name: part.triangles() for name, part in parts.items()})
    for part in parts.values():
        whole.add(part)
    return without_twists(whole)
