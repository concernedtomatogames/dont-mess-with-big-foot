"""The shapes of the Painter: loose dark waves down to her shoulders, a sweater with a rolled neck, and dungarees with their legs
turned up.

She is made on BodyTemplateFemale.blend. Parts of the head are measured from the chin until the end. Meters, Z up, she faces -Y and
her left is +X.
"""
import math
import os
import sys

import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [os.path.join(HERE, "..", one) for one in ("Adventurer", "Birdwatcher", "DiscoChampion", "Explorer")]
import adventurer as man  # noqa: E402
import body_template as body  # noqa: E402
import champion  # noqa: E402
import female_template as female  # noqa: E402
from birdwatcher import from_blend, tree_of, turned, unit, warp  # noqa: E402
from body_template import CHIN, EYE, Part, face_y, on_head, smooth, spline, without_twists  # noqa: E402
from champion import Chest, outwards  # noqa: E402

WAIST = .822            # the seam between the trousers and the bib
BIB = 1.000             # its upper edge
PART_X = .034           # where her hair is parted
ENDS = -.088            # how far down it goes


# ---------------------------------------------------------------- face

def nose():
    """Small and straight, with a narrow tip."""
    def shape(p, q):
        t = (1 - p[2]) / 2
        ball = math.exp(-((t - .74) / .25) ** 2)
        return np.array([q[0] * (.54 + .34 * ball), q[1] * (.46 + .26 * t) - .010 * ball * (1 - min(abs(p[0]), 1) ** 2 * .6), q[2] + .004 * t * (1 - p[1])])
    y = float(face_y(0, .175))
    return body.rounded_box((0, y + .004, .174), (.0270, .036, .0400), (6, 5, 6), 3.2, shape, "Nose", open_back=True)


def softer(p):
    """Round cheeks and a small chin."""
    p = np.array(p, dtype=float)
    h, x = p[:, 2] - CHIN, np.abs(p[:, 0])
    out = p.copy()
    out[:, 0] *= 1 - .100 * smooth(.125, .020, h) * smooth(.045, .120, x)
    out[:, 2] -= .006 * smooth(.050, .0, h) * smooth(.080, .020, x)
    return out


def brow(side):
    """Dark and full, almost straight. Calm, they come down a little: she is measuring something."""
    part = body.rounded_box((0, 0, 0), (.0460, .0085, .0098), (9, 2, 3), 2.9, None, "Brow", open_back=True)
    for i, q in enumerate(part.v):
        u = q[0] / .0460
        x = .0940 + q[0]
        z = .2900 + q[2] * (1 - .48 * u) - .0070 * (u - .30) ** 2 + .0015 * u
        part.v[i] = np.array([x, float(face_y(x, z)) + q[1] + .001, z])
    part.uv = [[(part.v[i][2] - part.v[i][0] * .35, part.v[i][0]) for i in f] for f in part.f]
    for i, p in enumerate(part.v):
        inner = 1 - float(smooth(.03, .13, p[0]))

        def moved(up):
            return p[0], p[1] + float(face_y(p[0], p[2] + up)) - float(face_y(p[0], p[2])), p[2] + up
        part.key("Fear", i, moved(.010 + .024 * inner))
        part.key("Calm", i, moved(.009 if side > 0 else -.004))
    return part if side > 0 else part.mirrored()


# ---------------------------------------------------------------- hair

def hairline(y):
    """It covers the ears, so she has none."""
    return np.interp(y, [-.16, -.130, -.105, -.080, -.055, -.02, .05, .17], [.398, .378, .320, .215, .115, .095, .082, .070])


def thickness(p):
    return .020 - .006 * float(smooth(.38, .45, p[2]))


def way_of(a):
    """A direction around the head. 0 is in front, and it grows to her left."""
    return np.array([math.sin(a), -math.cos(a), 0])


def fall(a, z, away):
    """Where hair hangs at the height z: straight down from the widest place of the head, a little wider at its ends."""
    p = on_head(way_of(a) * .2 + (0, 0, .225))[0]
    p[2] = 0
    return p + way_of(a) * (away + .010 * float(smooth(.10, ENDS, z))) + (0, 0, z)


def curtain():
    """What is behind the locks, so that nobody sees through them. From far away it is all of her hair."""
    part = Part()
    angles, heights = np.radians(np.linspace(72, 288, 23)), np.linspace(.250, ENDS + .026, 6)
    sides = []
    for away in (.016, .001):
        sides.append([[part.vert(fall(a, z + .010 * math.sin(n * 2.1) * (m == 5), away + .005 * math.sin(n * 1.7 + m * 1.2) - .010 * (m == 5) * (away > .01)))
                       for n, a in enumerate(angles)] for m, z in enumerate(heights)])
    outer, inner = sides

    def uv(m, n):
        return n * .028, -heights[m]
    for m in range(5):
        for n in range(22):
            q = ((m, n), (m + 1, n), (m + 1, n + 1), (m, n + 1))
            part.face([outer[i][j] for i, j in q], "Under", [uv(*c) for c in q])
            part.face([inner[i][j] for i, j in q][::-1], "Under", [uv(*c) for c in q][::-1])
        for n, turn in ((0, 1), (22, -1)):
            f, t = (inner[m][n], inner[m + 1][n], outer[m + 1][n], outer[m][n]), [(0, 0), (0, .05), (.015, .05), (.015, 0)]
            part.face(f[::turn], "Under", t[::turn])
    for n in range(22):
        part.face((inner[5][n], inner[5][n + 1], outer[5][n + 1], outer[5][n]), "Under", [(n * .028, 0), (n * .028 + .028, 0), (n * .028 + .028, .015), (n * .028, .015)])
    f = part.f[0]
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]) @ way_of(angles[0]) < 0:
        part.f, part.uv = [f[::-1] for f in part.f], [uv[::-1] for uv in part.uv]
    return part


def wave(roots, a, end, phase, wide, mat="Lock", count=21, swing=.0150, away=.020, sides=6):
    """A lock that starts on her head at `roots`, and from the ears down hangs in soft waves. Its end turns away from her."""
    line = on_head(spline(roots, 4))
    points = [q + outwards(q) * up for q, up in zip(line, (.009, .016, .021, .022))]
    side = way_of(a + math.pi / 2)
    for z in np.linspace(.215, end, 9):
        t = float(smooth(.29, .08, z))
        s = phase + (.225 - z) * 2 * math.pi / .172
        points.append(fall(a, z, away) + side * math.sin(s) * swing * t + way_of(a) * (math.cos(s) * .0100 * t + .010 * float(smooth(end + .050, end, z))))
    points.append(points[-1] + side * math.cos(phase) * .008 + way_of(a) * .010 - (0, 0, .010))
    widths = [wide * w for w in (.40, .80, 1, 1, 1, 1, 1, .98, .92, .80, .52, .05)]
    thick = [.006, .013, .016, .017, .017, .017, .016, .016, .015, .013, .009, .001]
    return man.lock(points, widths, thick, count, mat, lambda p: unit([p[0], p[1], .25 * max(p[2] - .25, 0) * 8]), sides, hollow=True)


def hair():
    whole = champion.shell(hairline, thickness, 32, 10, "Hair").add(curtain())
    # Two layers: the lower one shows between the locks of the upper one. Neighbors wave almost together.
    for layer, (angles, end, wide, away) in enumerate(((np.linspace(96, 264, 6), ENDS, .0440, .014), (np.linspace(84, 276, 7), ENDS + .034, .0470, .025))):
        for n, degrees in enumerate(angles):
            a = math.radians(degrees)
            y = float(np.interp(-math.cos(a), [-.35, .2, 1], [-.085, .0, .105]))
            top, edge = np.array([PART_X, y, .47]), fall(a, .30, 0)
            whole.add(wave([top, top * .5 + edge * .5 + (0, 0, .055), edge + (0, 0, .050), fall(a, .285, 0)], a, end + .010 * math.sin(n * 2.3 + layer),
                           n * .75 + layer * 2.2, wide, count=17 + 3 * layer, away=away, sides=5 + layer))
    # The waves next to her face. On her right they cross the forehead.
    for roots, a, end, phase, away in (
            ([(PART_X, -.110, .462), (-.030, -.160, .428), (-.098, -.160, .380), (-.146, -.128, .305)], -64, ENDS + .024, .6, .021),
            ([(PART_X, -.090, .466), (-.050, -.125, .445), (-.122, -.125, .385), (-.158, -.090, .300)], -78, ENDS + .006, 1.9, .027),
            ([(PART_X + .004, -.110, .462), (.072, -.158, .420), (.122, -.146, .362), (.152, -.118, .295)], 65, ENDS + .014, 2.8, .021),
            ([(PART_X + .004, -.080, .466), (.090, -.115, .430), (.145, -.105, .360), (.160, -.080, .290)], 79, ENDS, 4.1, .027)):
        whole.add(wave(roots, math.radians(a), end, phase, .0400, "Fringe", 21, .0135, away))
    # A thin one that always gets loose, in front of her right eyebrow.
    roots = on_head([(.010, -.150, .430), (-.030, -.165, .395), (-.062, -.160, .350)])
    points = [q + outwards(q) * up for q, up in zip(roots, (.020, .026, .022))]
    points += [np.array(p) for p in ((-.090, -.184, .315), (-.120, -.178, .288), (-.128, -.173, .262), (-.114, -.180, .245))]
    whole.add(man.lock(points, [.004, .010, .012, .011, .009, .006, 0], .007, 16, "Fringe", lambda p: outwards(p), 5))
    return whole


def head():
    skin = champion.mouth(Part().add(body.head_part()), (.0096, .0074, .0036, 0), (-.0002, -.0030, -.0060, -.0032), (.0015, .0150, .0015))
    skin = skin.without(lambda c, m: m == "Skin" and c[2] > max(hairline(c[1] + d) for d in (-.03, 0, .03)) + .030)
    whole = Part().add(skin, (0, 0, CHIN))
    warp(whole, female.face)
    warp(whole, softer)
    ball = body.sphere_front((EYE[0], body.EYE_Y, EYE[1]), body.EYE_BALL, [.26, .50, .72, .94, 1.15], 20, "Eye_L")
    for part in (ball, ball.mirrored(), nose(), champion.teeth_and_tongue(.004), brow(1), brow(-1), hair()):
        whole.add(part, (0, 0, CHIN))
    return whole


# ---------------------------------------------------------------- clothes

def facing_out(part, middle_of):
    """Turns the whole piece if its first face looks to the inside."""
    f = part.f[0]
    c = np.mean([part.v[i] for i in f], axis=0)
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]) @ (c - middle_of(c)) < 0:
        part.f, part.uv = [f[::-1] for f in part.f], [uv and uv[::-1] for uv in part.uv]
    return part


def tube_on(tree, profile, mat, group, axis=(0, 0), sides=24, reach=.20, wrap=.07):
    """Rings of cloth around a leg or the neck. The profile has (height, how far from what is under it, height to measure it)."""
    part, last, length = Part(), None, 0
    for k, (z, away, at) in enumerate(profile):
        ring = []
        for a in np.linspace(0, 2 * math.pi, sides, endpoint=False):
            way, middle = way_of(a), np.array([axis[0], axis[1], 0.0])
            hit = tree.ray_cast(Vector(middle + (0, 0, at)), Vector(way), reach)[0]
            far = np.linalg.norm(np.array(hit)[:2] - middle[:2]) if hit else .05
            ring.append(part.vert(middle + way * (far + away) + (0, 0, z), group))
        length += math.hypot(z - profile[k - 1][0], away - profile[k - 1][1]) if k else 0
        if last:
            for m in range(sides):
                o, turn = (m + 1) % sides, 2 * math.pi * wrap / sides
                part.face((last[0][m], last[0][o], ring[o], ring[m]), mat, [(m * turn, last[1]), ((m + 1) * turn, last[1]), ((m + 1) * turn, length), (m * turn, length)])
        last = ring, length
    # The ring that is the farthest out says which side is outside.
    out = max(range(len(profile) - 1), key=lambda k: profile[k][1] + profile[k + 1][1]) * sides
    f = part.f[out]
    c = np.mean([part.v[i] for i in f], axis=0)
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]) @ (c - np.array([axis[0], axis[1], c[2]])) < 0:
        part.f, part.uv = [f[::-1] for f in part.f], [uv[::-1] for uv in part.uv]
    return part


def strap(trees, points, half, high, mat, count=16):
    """A flat band that lies on the clothes, `high` above them."""
    part, rows, length = Part(), [], 0
    line = spline(points, count)
    for _ in range(3):
        for n in range(count):
            for tree in trees:
                near, normal, _, _ = tree.find_nearest(Vector(line[n]))
                line[n] = line[n] + np.array(normal) * max(.003 - (Vector(line[n]) - near).dot(normal), 0)
        line[1:-1] = line[1:-1] * .5 + (line[:-2] + line[2:]) * .25
    way = np.gradient(line, axis=0)
    for n in range(count):
        found = [tree.find_nearest(Vector(line[n])) for tree in trees]
        near, normal, _, _ = min(found, key=lambda one: one[3])
        normal = np.array(normal)
        side = unit(np.cross(way[n], normal))
        length += np.linalg.norm(line[n] - line[n - 1]) if n else 0
        rows.append([(part.vert(line[n] + side * half * s + normal * up, "Body"), (half * s, length)) for s, up in ((-1, -.005), (-.92, high), (.92, high), (1, -.005))])
    for a, b in zip(rows, rows[1:]):
        for m in range(3):
            q = (a[m], b[m], b[m + 1], a[m + 1])
            part.face([one[0] for one in q], mat, [one[1] for one in q])
    return facing_out_from(part, trees)


def facing_out_from(part, trees):
    f = part.f[len(part.f) // 2 // 3 * 3 + 1]
    c = np.mean([part.v[i] for i in f], axis=0)
    normal = min((tree.find_nearest(Vector(c)) for tree in trees), key=lambda one: one[3])[1]
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]) @ np.array(normal) < 0:
        part.f, part.uv = [f[::-1] for f in part.f], [uv[::-1] for uv in part.uv]
    return part


def sweater(skin):
    """Of thick wool, loose on the arms. Its neck is another piece."""
    def keep(c):
        return c[2] > .770 and c[2] < 1.168 and not man.is_hand(c) and abs(c[0]) < .2 or (abs(c[0]) > .2 and c[2] > .5 and not man.is_hand(c))

    def thick(p):
        if abs(p[0]) > .19:
            r = man.reach(p)
            cuff = float(smooth(man.ARM - .048, man.ARM - .026, r))
            return .0130 + .0100 * float(smooth(man.ARM - .20, man.ARM - .07, r)) * (1 - cuff) - .0020 * cuff
        return .0110 - .0060 * float(smooth(1.120, 1.160, p[2]))
    return man.garment(skin, keep, "Knit", thick)


def rolled_neck(skin):
    near = skin.without(lambda c, m: abs(c[0]) > .15 or c[2] < 1.05)
    return tube_on(tree_of(near), [(1.128, .004, 1.150), (1.134, .018, 1.150), (1.150, .0235, 1.160), (1.176, .0240, 1.176), (1.200, .0225, 1.200), (1.213, .0150, 1.206),
                                   (1.212, .0060, 1.206), (1.190, .0030, 1.190)], "Neck", "Body", (0, .014), 24)


def trousers(skin):
    """Wide and straight, up to her waist."""
    cloth = man.garment(skin, lambda c: .150 < c[2] < .845 and abs(c[0]) < .19, "Denim", lambda p: .0150 + .0030 * float(smooth(.70, .60, p[2])))
    for i, p in enumerate(cloth.v):
        t = float(smooth(.600, .400, p[2]))
        side = 1 if p[0] > 0 else -1
        middle = np.array([np.interp(p[2], [.085, .345, .60], [.086, .080, .068]), np.interp(p[2], [.085, .345, .60], [.012, -.004, .004])])
        q = (np.array([abs(p[0]), p[1]]) - middle) * (1 + t * np.array([.20, .26]))
        x, y = middle + q + (.006 * t, 0)
        x = max(x, .006) if t > 0 else x
        cloth.v[i] = np.array([side * x, y, max(p[2], .168)])
    return cloth


def turn_ups(cloth, low=.146, high=.206, out=.0075, mat="Cuff", middle=(.0925, .010), at=.208):
    """The legs turned up at the bottom."""
    left = cloth.without(lambda c, m: c[0] < .004 or c[2] > .32)
    one = tube_on(tree_of(left), [(high - .004, .0005, at), (high, out, at), (low + .004, out + .0015, at), (low, .0030, at), (low + .004, -.0060, at), (low + .030, -.0080, at)],
                  mat, "Leg_L", middle, 18, .12, .065)
    return Part().add(one).add(one.mirrored())


def bib(chest):
    """It lies on the sweater, with a pocket that is painted on it."""
    part, across, rows = Part(), np.linspace(-1, 1, 9), []
    heights = [WAIST - .012, .855, .890, .925, .962, BIB]
    for z in heights:
        half = float(np.interp(z, [WAIST, .88, BIB], [.100, .082, .070]))
        y = [chest.at(half * s, z)[1] for s in across]
        # Cloth goes from one high place to the next.
        row = []
        for n, s in enumerate(across):
            tight = min(y[n], *[(y[i] * (k - n) + y[k] * (n - i)) / (k - i) for i in range(n) for k in range(n + 1, 9)] or [y[n]])
            row.append(np.array([half * s, tight - .0085, z]))
        rows.append(row)
    top = [[part.vert(p, "Body") for p in row] for row in rows]
    for m in range(5):
        for n in range(8):
            q = ((m, n), (m, n + 1), (m + 1, n + 1), (m + 1, n))
            part.face([top[i][j] for i, j in q], "Bib", [(rows[i][j][0], rows[i][j][2]) for i, j in q])
    rim = [(m, 0) for m in range(5, -1, -1)] + [(0, n) for n in range(1, 9)] + [(m, 8) for m in range(1, 6)] + [(5, n) for n in range(7, 0, -1)]
    inner = {c: part.vert(rows[c[0]][c[1]] + (0, .0120, 0), "Body") for c in rim}
    for c, d in zip(rim, rim[1:] + rim[:1]):
        q = [(rows[i][j][0], rows[i][j][2]) for i, j in (d, c)]
        part.face((top[d[0]][d[1]], top[c[0]][c[1]], inner[c], inner[d]), "Bib", [*q, (q[1][0], q[1][1] + .0001), (q[0][0], q[0][1] + .0001)])
    return part


def straps(knit, trouser, chest):
    """They cross on her back. Each has a brass button in front."""
    trees, part = (tree_of(knit), tree_of(trouser)), Part()
    for s in (1, -1):
        part.add(strap(trees[:1], [(s * .056, -.118, .985), (s * .062, -.104, 1.040), (s * .074, -.070, 1.092), (s * .084, -.010, 1.118), (s * .076, .052, 1.100), (s * .046, .100, 1.030),
                                   (s * .004, .112, .940), (-s * .036, .108, .868), (-s * .044, .104, .815)], .0125, .0068 + .0016 * (s > 0), "Strap", 15))
        at = chest.at(s * .056, .984, .0120)
        part.add(turned([(0, -.004), (.0100, -.004), (.0108, .0), (.0070, .0030), (0, .0030)], at, (0, -1, .12), 10, ["Button"] * 4, "Body"))
    return part


def brush(trouser):
    """It hangs in a loop on her right thigh, and it is still wet."""
    tree, part = tree_of(trouser), Part()
    hit = np.array(tree.ray_cast(Vector((-.22, .004, .520)), Vector((1, 0, 0)))[0])
    low = np.array(tree.ray_cast(Vector((-.22, .010, .430)), Vector((1, 0, 0)))[0])
    way = unit(hit - low)
    start = low + (-.0095, 0, 0)
    part.add(turned([(0, -.002), (.0034, .0), (.0052, .040), (.0044, .100)], start, way, 7, ["Handle"] * 3, "Leg_R"))
    part.add(turned([(.0044, .098), (.0070, .102), (.0074, .124)], start, way, 7, ["Metal"] * 2, "Leg_R"))
    part.add(turned([(.0072, .123), (.0098, .138), (.0070, .156), (0, .170)], start, way, 7, ["Bristle"] * 3, "Leg_R"))
    part.add(body.rounded_box(start + way * .072 + (.004, 0, 0), (.0095, .0120, .0110), (2, 3, 2), 4, None, "Loop", "Leg_R"))
    return part


def socks(skin):
    return man.garment(skin, lambda c: .080 < c[2] < .200 and abs(c[0]) < .21, "Sock", .0070)


def sneakers(skin):
    """High ones of canvas, with a cap of rubber on the toes."""
    shoe = man.garment(skin, lambda c: c[2] < .112 and abs(c[0]) < .25, "Shoe",
                       lambda p: .0095 + .0060 * float(smooth(-.08, -.14, p[1])) + .0030 * float(smooth(.034, .020, p[2])))
    for i, p in enumerate(shoe.v):
        shoe.v[i] = np.array([p[0], p[1], max(p[2], 0.0)])
    for n, f in enumerate(shoe.f):
        if np.mean([shoe.v[i][2] for i in f]) < .006:
            shoe.mat[n] = "Sole"
    return shoe


def painter():
    skin = from_blend(female.FEMALE)
    knit, trouser = sweater(skin), trousers(skin)
    chest = Chest(knit, trouser)
    parts = {"knit": knit, "neck": rolled_neck(skin), "trousers": trouser, "turn-ups": turn_ups(trouser), "bib": bib(chest), "straps": straps(knit, trouser, chest),
             "brush": brush(trouser), "socks": socks(skin), "sneakers": sneakers(skin)}
    # What the clothes cover is left out.
    parts["skin"] = skin.without(lambda c, m: c[2] > 1.312 or not (c[2] > 1.170 or man.is_hand(c) or (abs(c[0]) > .3 and man.reach(c) > man.ARM - .04)))
    whole = head()
    print("head", whole.triangles(), {name: part.triangles() for name, part in parts.items()})
    for part in parts.values():
        whole.add(part)
    return without_twists(whole)
