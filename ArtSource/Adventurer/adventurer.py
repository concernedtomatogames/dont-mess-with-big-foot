"""The adventurer of the reference photo: the shared body plus his hair, brows, moustache and clothes."""
import math

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import body_template as body
from body_template import CHIN, HEAD_MID, Part, face_y, on_head, smooth, spline


def lock(points, widths, thick, count, mat, out=None, sides=6, twist=0.0, group="Head", hollow=False):
    """A lock of hair along a curve: flat side out, pointed where its width is 0. `out` gives the outward direction."""
    line = spline(points, count)
    t = np.linspace(0, 1, count)
    wide = np.interp(t, np.linspace(0, 1, len(widths)), widths)
    high = np.interp(t, np.linspace(0, 1, len(thick)), thick) if np.ndim(thick) else thick * np.sqrt(
        np.clip(wide / max(widths), 0, 1))
    along = np.gradient(line, axis=0)
    along /= np.linalg.norm(along, axis=1, keepdims=True)
    length = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    part, last = Part(), None
    for n in range(count):
        o = out(line[n]) if out else line[n] - HEAD_MID
        side = np.cross(o, along[n])
        side /= np.linalg.norm(side)
        up = np.cross(along[n], side)
        a = twist * t[n]
        side, up = side * math.cos(a) + up * math.sin(a), up * math.cos(a) - side * math.sin(a)
        if wide[n] < 1e-4:
            ring = [part.vert(line[n], group)]
        else:
            ring = [part.vert(line[n] + side * wide[n] * math.cos(b) + up * high[n] * (
                math.sin(b) if math.sin(b) > 0 else math.sin(b) * 0.45), group)
                for b in np.linspace(-math.pi / 6, math.pi * 7 / 6, sides)]
        if last:
            for m in range(sides):
                if hollow and m == sides - 1 and len(last) == len(ring) and t[n] < .62:
                    continue    # faces the head, nobody sees it
                o2 = (m + 1) % sides
                us = [m / sides * 4 * max(widths), (m + 1) / sides * 4 * max(widths)]
                if len(last) == 1:
                    part.face((last[0], ring[o2], ring[m]), mat,
                              [(sum(us) / 2, length[n - 1]), (us[1], length[n]), (us[0], length[n])])
                elif len(ring) == 1:
                    part.face((last[m], last[o2], ring[0]), mat,
                              [(us[0], length[n - 1]), (us[1], length[n - 1]), (sum(us) / 2, length[n])])
                else:
                    part.face((last[m], last[o2], ring[o2], ring[m]), mat,
                              [(us[0], length[n - 1]), (us[1], length[n - 1]), (us[1], length[n]), (us[0], length[n])])
        elif len(ring) > 1 and not hollow:
            part.face(ring[::-1], mat, [(0, 0)] * len(ring))
        last = ring
    if len(last) > 1:
        part.face(last, mat, [(0, length[-1])] * len(last))
    return part


# ---------------------------------------------------------------- hair

def under_hair(c, m, margin=0.0):
    """True for the part of the head that hair covers, at least `margin` away from the hairline."""
    if m != "Skin":
        return False
    line = np.interp(c[1], [-.16, -.125, -.10, -.06, -.02, .035, .06, .17], [.43, .395, .31, .20, .215, .225, .10, .075])
    return c[2] > line + margin and not (c[1] < -.13 and c[2] < .395 + margin)


def hair():
    all_hair = Part()
    rng = np.random.default_rng(3)

    # The scalp: the back and top of the head, slightly larger, so no skin shows between the locks.
    scalp = body.head_part().without(lambda c, m: not under_hair(c, m))
    used = {}
    for f in scalp.f:
        for a, b in zip(f, f[1:] + f[:1]):
            used[a, b] = True
    rim = {a for a, b in used if (b, a) not in used}
    # The edge dives under the skin, which hides its steps.
    scalp.v = [HEAD_MID + (p - HEAD_MID) * (0.985 if i in rim else 1.035) for i, p in enumerate(scalp.v)]
    scalp.keys = {}
    scalp.mat = ["Hair"] * len(scalp.f)
    scalp.uv = [[(math.atan2(scalp.v[i][0], scalp.v[i][1] + .3) * .17, scalp.v[i][2]) for i in f] for f in scalp.f]
    all_hair.add(scalp)

    def add(points, width, thick, count=9, **more):
        all_hair.add(lock(points, width, thick, count, "Hair", **{"hollow": True, **more}))

    # Back and sides, from the crown down to the neck and in front of the ears.
    for n, a in enumerate(np.radians([-88, -62, -37, -12, 12, 37, 62, 88])):
        beside = abs(a) > 1.3
        end = 0.125 if beside else 0.040 + 0.022 * (n % 2)
        around = np.array([math.sin(a), math.cos(a), 0])
        crown = np.array([.010, .035, 0])
        pts = [crown + around * .035 + (0, 0, .462), crown + around * .100 + (0, 0, .448)]
        for z in np.linspace(0.36, end, 4):
            p = on_head([around * .2 + (0, .055 if beside else 0, z)])[0]
            pts.append(np.array([p[0] * 1.07, p[1] * 1.07, z]))
        pts[-1] = pts[-1] * (1.04, 1.06, 1)
        add(pts, [.012, .034, .050, .054, .050, .036, 0], [.012, .020, .022, .022, .020, .014, .004], 10)
    for side in (1, -1):    # sideburns
        add([(side * .158, -.062, .33), (side * .166, -.062, .24), (side * .166, -.050, .170), (side * .160, -.034, .108)],
            [.044, .040, .026, 0], [.012, .012, .008, .003], 7)
        add([(side * .158, -.030, .33), (side * .168, -.012, .27), (side * .168, .020, .232), (side * .166, .052, .205)],
            [.036, .034, .024, 0], [.012, .012, .009, .003], 7)

    # The big sweep: from the parting on his left, over the top, to curls that flip out on his right.
    part_x = 0.070
    for n, y in enumerate((.115, .060, .005, -.050, -.098)):
        drop = [.03, .012, 0, -.012, -.030][n]
        jig = rng.uniform(-.008, .008, 3)
        add([(part_x + .012, y, .418 + .004 * n), (.030, y - .004, .474 + jig[0]), (-.050, y - .006, .480 + jig[1]),
             (-.125, y - .004, .430 + drop * .4), (-.172, y - .002, .345 + drop + jig[2]),
             (-.205, y - .008, .295 + drop), (-.248, y - .016, .312 + drop + jig[1])],
            [.030, .046, .052, .052, .046, .034, 0], .030, 12)
    # Lower layer of curls on his right side.
    for n, (y, z) in enumerate(((.085, .235), (.030, .222), (-.030, .232), (-.078, .262))):
        add([(-.120, y, .400), (-.168, y, .345), (-.190, y - .002, .285), (-.214, y - .006, z + .016), (-.250, y - .014, z + .014)],
            [.040, .044, .038, .024, 0], .020, 9)
    # The front of the sweep, falling across the forehead.
    add([(.078, -.128, .392), (.050, -.150, .438), (-.010, -.160, .452), (-.070, -.158, .420), (-.125, -.150, .365),
         (-.172, -.135, .318), (-.226, -.130, .322)], [.022, .040, .046, .044, .036, .022, 0], .030, 13)
    add([(.080, -.146, .372), (.052, -.168, .408), (.005, -.180, .410), (-.045, -.184, .378), (-.090, -.180, .338),
         (-.140, -.168, .306), (-.190, -.158, .304)], [.016, .034, .042, .040, .032, .020, 0], .026, 13)
    add([(.078, -.152, .360), (.048, -.172, .376), (.012, -.182, .356), (-.022, -.184, .325), (-.058, -.182, .302),
         (-.104, -.178, .300)], [.010, .024, .030, .028, .018, 0], .020, 11)
    add([(-.060, -.176, .372), (-.104, -.172, .332), (-.140, -.160, .296), (-.176, -.150, .272), (-.214, -.146, .276)],
        [.022, .030, .026, .016, 0], .018, 9)

    # The smaller side, from the parting down to his left, with the ends turned out.
    for n, y in enumerate((.115, .065, .015, -.035, -.082, -.122)):
        front = smooth(-.03, -.12, y)
        z = .262 + .010 * (n % 2) + .020 * float(front)
        add([(part_x + .004, y, .418 + .002 * n), (.112, y - .003, .446 - .030 * float(front)), (.158, y - .004, .404 - .012 * float(front)),
             (.183, y - .002, .335), (.186, y - .004, z + .022), (.222 + .006 * (n % 2), y - .012, z - .012)],
            [.026, .040, .042, .038, .028, 0], .024, 11, hollow=n < 4)
    add([(.080, -.146, .386), (.110, -.158, .392), (.142, -.152, .362), (.160, -.138, .318), (.164, -.128, .272),
         (.180, -.126, .240)], [.012, .024, .028, .026, .018, 0], .016, 10, hollow=False)
    return all_hair


# ---------------------------------------------------------------- brows and moustache

def brow():
    """His left eyebrow: a thick bar with round ends, bent to follow the forehead."""
    part = body.rounded_box((0, 0, 0), (.0565, .013, .0190), (10, 2, 4), 3.4, None, "Hair", open_back=True)
    for i, q in enumerate(part.v):
        u = q[0] / .0565
        x = .0895 + q[0]
        z = .2790 + q[2] * (1 - .10 * u) - .0085 * (u + .15) ** 2 - .003 * u
        part.v[i] = np.array([x, float(face_y(x, z)) + q[1] + .001, z])
    # Hairs lean outwards.
    part.uv = [[(part.v[i][2] - part.v[i][0] * .35, part.v[i][0]) for i in f] for f in part.f]
    for i, p in enumerate(part.v):
        inner = 1 - smooth(.03, .13, p[0])

        def moved(up):
            z = p[2] + up
            return p[0], p[1] + float(face_y(p[0], z)) - float(face_y(p[0], p[2])), z
        part.key("Fear", i, moved(.012 + .020 * inner))
        part.key("Calm", i, moved(-.005 + .003 * inner))
    return part


def moustache():
    """The left half: thick by the nose, drooping past the corner of the mouth."""
    forward = lambda p: np.array([p[0] * 1.6, -1.0, -0.15])
    pts = []
    for x, z in ((.000, .118), (.026, .121), (.054, .114), (.082, .097), (.103, .077), (.113, .062)):
        pts.append((x, float(face_y(x, z)) - .002, z))
    part = lock(pts, [.0225, .029, .0325, .029, .021, .0085], [.016, .024, .026, .022, .015, .006], 11, "Hair", forward, 10)
    for i, p in enumerate(part.v):
        w = float(smooth(.03, .11, abs(p[0])))
        if p[0] < .004:
            p[0] = min(p[0], -.001)
        part.key("Fear", i, p + (.002 * w, 0, -.005 * w))
        part.key("Calm", i, p + (.004 * w, 0, .007 * w))
        part.key("MouthClosed", i, p + (0, 0, -.002))
    return part


# ---------------------------------------------------------------- clothes

def round_uv(part):
    """Pattern coordinates that wrap around the torso, the sleeves and the legs."""
    arm = body.WRIST - body.SHOULDER
    size = np.linalg.norm(arm)
    arm = arm / size
    for n, f in enumerate(part.f):
        c = np.mean([part.v[i] for i in f], axis=0)
        s = 1 if c[0] >= 0 else -1
        flip = np.array([s, 1, 1.0])
        q = c * flip - body.SHOULDER
        reach = float(np.dot(q, arm))
        on_arm = reach > 0.03 and np.linalg.norm(q - arm * reach) < 0.085
        out = []
        for i in f:
            p = part.v[i] * flip
            if on_arm:
                d = p - body.SHOULDER
                up = np.cross([0, -1.0, 0], arm)
                a, v, r = math.atan2(np.dot(d, up), -d[1]), np.dot(d, arm), .050
            elif c[2] < .56:
                a, v, r = math.atan2(p[0] - .078, -p[1]), p[2], .065
            else:
                slope = float(smooth(1.02, 1.09, p[2])) * max(p[0] - .08, 0)
                a, v, r = math.atan2(p[0] * s, -p[1]), p[2] - slope, .13
            out.append([a * r, v, r])
        base = out[0][0]
        for o in out:
            while o[0] - base > math.pi * o[2]:
                o[0] -= 2 * math.pi * o[2]
            while o[0] - base < -math.pi * o[2]:
                o[0] += 2 * math.pi * o[2]
        part.uv[n] = [(o[0], o[1]) for o in out]


def normals(part):
    v = np.array(part.v)
    out = np.zeros_like(v)
    for f in part.f:
        n = np.cross(v[f[2]] - v[f[0]], v[f[-1]] - v[f[1]])
        for i in f:
            out[i] += n
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)


def garment(skin, keep, mat, thick, hem=0.010):
    """Cloth cut from the body: the faces where keep(center) is true, pushed out, with a rolled hem on every edge."""
    cloth = skin.without(lambda c, m: not keep(c))
    n = normals(cloth)
    grow = np.array([thick(p) if callable(thick) else thick for p in cloth.v])
    inner = list(cloth.v)
    cloth.v = [p + d * g for p, d, g in zip(cloth.v, n, grow)]
    cloth.mat = [mat] * len(cloth.f)
    count = {}
    for f in cloth.f:
        for a, b in zip(f, f[1:] + f[:1]):
            count[a, b] = True
    edge = [(a, b) for a, b in count if (b, a) not in count]
    inside = {}
    for a, _ in edge:
        inside[a] = cloth.vert(inner[a] + n[a] * 0.001, cloth.group[a])
    for a, b in edge:
        cloth.face((b, a, inside[a], inside[b]), mat)
    round_uv(cloth)
    return cloth


def reach(p):
    """How far along the arm a point is, from the shoulder."""
    arm = body.WRIST - body.SHOULDER
    q = np.array(p) * (1 if p[0] >= 0 else -1, 1, 1) - body.SHOULDER
    return float(np.dot(q, arm / np.linalg.norm(arm)))


ARM = float(np.linalg.norm(body.WRIST - body.SHOULDER))


def is_hand(c):
    return abs(c[0]) > .30 and reach(c) > ARM + 0.016


def sweater(skin):
    def keep(c):
        return c[2] > .655 and c[2] < 1.112 and not is_hand(c) or (abs(c[0]) > .2 and c[2] > .5 and not is_hand(c))

    def thick(p):
        if abs(p[0]) > .19:
            cuff = smooth(ARM - .06, ARM - .03, reach(p))
            return .015 + .004 * float(smooth(ARM - .12, ARM - .07, reach(p))) - .004 * float(cuff)
        return .016 + .008 * float(smooth(.80, .72, p[2])) - .010 * float(smooth(.69, .66, p[2]))
    return garment(skin, keep, "Knit", thick)


def shirt(skin):
    return garment(skin, lambda c: 1.03 < c[2] < 1.150 and abs(c[0]) < .11 and c[1] < .02, "Shirt", .006)


def collar(cloth):
    """Two long knitted points over the sweater."""
    tree = BVHTree.FromPolygons([Vector(p) for p in cloth.v], cloth.f)
    inner = [(.010, -.072, 1.128), (.040, -.062, 1.150), (.068, -.022, 1.176), (.074, .020, 1.188), (.052, .068, 1.194),
             (0, .088, 1.196)]
    outer = [(.080, -.128, 1.000), (.122, -.098, 1.052), (.158, -.040, 1.092), (.150, .030, 1.110), (.088, .100, 1.108),
             (0, .122, 1.104)]
    across, down = 14, 6
    a, b = spline(inner, across), spline(outer, across)
    part = Part()
    top = []
    for i in range(across):
        rows = []
        for j in range(down):
            t = j / (down - 1)
            p = a[i] * (1 - t) + b[i] * t
            away = np.array([p[0], p[1] - .012, 0])
            away /= max(np.linalg.norm(away), 1e-6)
            p = p + (away * .014 + np.array([0, 0, .020])) * math.sin(math.pi * min(t * 1.25, 1)) * (0.35 + 0.65 * smooth(0, 3, i))
            for _ in range(3):
                near, normal, _, dist = tree.find_nearest(Vector(p))
                gap = (Vector(p) - near).dot(normal)
                if t > .3 and gap < .011:
                    p = p + np.array(normal) * (.011 - gap)
            rows.append(p)
        top.append(rows)
    top = np.array(top)
    du, dv = np.gradient(top, axis=0), np.gradient(top, axis=1)
    n = np.cross(dv, du)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    if n[across // 2, down // 2] @ (top[across // 2, down // 2] - (0, 0, 1.0)) < 0:
        n = -n
    n[-1, :, 0] = 0     # both halves meet at the back
    half = .0045
    up = [[part.vert(top[i, j] + n[i, j] * half * (1 if 0 < j < down - 1 and i > 0 else .5), "Body") for j in range(down)]
          for i in range(across)]
    lo = [[part.vert(top[i, j] - n[i, j] * half, "Body") for j in range(down)] for i in range(across)]
    step = np.linalg.norm(b[1:] - b[:-1], axis=1).mean()

    def uv(i, j):
        return i * step, j * .028

    for i in range(across - 1):
        for j in range(down - 1):
            q = ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))
            part.face([up[x][y] for x, y in q][::-1], "Collar", [uv(*c) for c in q][::-1])
            part.face([lo[x][y] for x, y in q], "Collar", [uv(*c) for c in q])
    edge = [(i, 0) for i in range(across)] + [(across - 1, j) for j in range(1, down)] + \
           [(i, down - 1) for i in range(across - 2, -1, -1)] + [(0, j) for j in range(down - 2, 0, -1)]
    for c, d in zip(edge, edge[1:] + edge[:1]):
        if c[0] == d[0] == across - 1:
            continue
        part.face((lo[d[0]][d[1]], lo[c[0]][c[1]], up[c[0]][c[1]], up[d[0]][d[1]]), "Collar", [uv(*d), uv(*c), uv(*c), uv(*d)])
    return part


def trousers(skin):
    return garment(skin, lambda c: .075 < c[2] < .69 and abs(c[0]) < .19 and c[1] > -.09, "Pants",
                   lambda p: .009 + .010 * float(smooth(.45, .12, p[2])))


def boots(skin):
    boot = garment(skin, lambda c: c[2] < .110 and abs(c[0]) < .25, "Boot",
                   lambda p: .008 + .004 * float(smooth(-.08, -.14, p[1])))
    for i, p in enumerate(boot.v):
        boot.v[i] = np.array([p[0], p[1], max(p[2], 0.0)])
    for n, f in enumerate(boot.f):
        if np.mean([boot.v[i][2] for i in f]) < .006:
            boot.mat[n] = "Sole"
    return boot


def adventurer():
    skin = body.body_part()
    knit = sweater(skin)
    wear = [knit, shirt(skin), trousers(skin), boots(skin)]
    one = collar(knit)
    wear.append(Part().add(one).add(one.mirrored()).welded())
    # What the clothes cover is left out: only the neck and the hands stay.
    bare = skin.without(lambda c, m: c[2] > 1.312 or not (c[2] > 1.135 or (is_hand(c) or (abs(c[0]) > .3 and reach(c) > ARM - .05))))
    b, m = brow(), moustache()
    whole = body.head_assembled([hair(), b, b.mirrored(), m, m.mirrored()], lambda c, mat: under_hair(c, mat, .034))
    for part in (bare, *wear):
        whole.add(part)
    return whole
