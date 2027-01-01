"""The shapes of the Explorer: a thick braid over her shoulder, an anorak with a belt and a coil of rope, shorts, thick socks and big
boots.

She is made on BodyTemplateFemale.blend. Parts of the head are measured from the chin until the end. Meters, Z up, she faces -Y and
her left is +X.
"""
import math
import os
import sys

import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [os.path.join(HERE, "..", one) for one in ("Adventurer", "Birdwatcher", "DiscoChampion")]
import adventurer as man  # noqa: E402
import body_template as body  # noqa: E402
import champion  # noqa: E402
import female_template as female  # noqa: E402
from birdwatcher import border, from_blend, tree_of, turned, unit, warp  # noqa: E402
from body_template import CHIN, EYE, Part, face_y, on_head, smooth, spline, without_twists  # noqa: E402
from champion import Chest, outwards, ribbon  # noqa: E402

OPEN_LOW, OPEN_HIGH, OPEN_WIDE = .995, 1.110, .046     # the anorak is unzipped down to here
BELT = .792         # the height of its middle


# ---------------------------------------------------------------- face

def nose():
    """Small, with a round tip that looks up."""
    def shape(p, q):
        t = (1 - p[2]) / 2
        ball = math.exp(-((t - .72) / .26) ** 2)
        return np.array([q[0] * (.56 + .40 * ball), q[1] * (.46 + .22 * t) - .012 * ball * (1 - min(abs(p[0]), 1) ** 2 * .6), q[2] + .006 * t * (1 - p[1])])
    y = float(face_y(0, .175))
    return body.rounded_box((0, y + .004, .174), (.0285, .036, .0400), (6, 5, 6), 3.2, shape, "Nose", open_back=True)


def grown(p):
    """Flatter cheeks and a narrower chin than the template, so that she looks about 30."""
    p = np.array(p, dtype=float)
    h, x = p[:, 2] - CHIN, np.abs(p[:, 0])
    out = p.copy()
    out[:, 0] *= 1 - .085 * smooth(.165, .045, h) * smooth(.045, .120, x)
    out[:, 2] -= .008 * smooth(.050, .0, h) * smooth(.080, .020, x)
    return out


def brow(side):
    """Thin at the outer end, with a soft arch. Calm, she raises the right one a little."""
    part = body.rounded_box((0, 0, 0), (.0450, .0075, .0074), (9, 2, 3), 2.8, None, "Brow", open_back=True)
    for i, q in enumerate(part.v):
        u = q[0] / .0450
        x = .0945 + q[0]
        z = .2960 + q[2] * (1 - .50 * u) - .0080 * (u - .22) ** 2
        part.v[i] = np.array([x, float(face_y(x, z)) + q[1] + .001, z])
    part.uv = [[(part.v[i][2] - part.v[i][0] * .35, part.v[i][0]) for i in f] for f in part.f]
    for i, p in enumerate(part.v):
        inner = 1 - float(smooth(.03, .13, p[0]))

        def moved(up):
            return p[0], p[1] + float(face_y(p[0], p[2] + up)) - float(face_y(p[0], p[2])), p[2] + up
        part.key("Fear", i, moved(.010 + .022 * inner))
        part.key("Calm", i, moved(-.001 if side > 0 else .011))
    return part if side > 0 else part.mirrored()


# ---------------------------------------------------------------- hair

def hairline(y):
    """It covers the ears, so she has none."""
    return np.interp(y, [-.16, -.130, -.105, -.080, -.055, -.02, .05, .17], [.392, .372, .315, .215, .115, .095, .082, .070])


def thickness(p):
    return .019 - .007 * float(smooth(.38, .45, p[2]))


def over_head(points, lift, count):
    """A smooth line on the head, lifted from it."""
    line = spline(points, count)
    lift = np.interp(np.linspace(0, 1, count), np.linspace(0, 1, len(lift)), lift)
    return [q + outwards(q) * up for q, up in zip(on_head(line), lift)]


def hair():
    """Parted on her right. Everything goes back and around to her left, where the braid starts."""
    whole = champion.shell(hairline, thickness, 32, 10, "Hair")

    def add(points, lift, widths, thick, count, mat="Lock"):
        whole.add(man.lock(over_head(points, lift, count), widths, thick, count, mat, lambda p: outwards(p), 5, hollow=True))

    low, flat = [.010, .015, .014, .014, .012], [.014, .034, .037, .034, .020]
    for n, y in enumerate((.110, .060, .005, -.050, -.100)):
        add([(-.030, y, .47), (.060, y + .004, .46), (.140, y * .9 + .012, .380), (.170, y * .68 + .034, .270), (.150, .070 + y * .25, .165), (.130, .105, .108)],
            low, flat, .015, 12)
    for n, y in enumerate((.085, .030, -.030, -.090)):
        down = .240 - .029 * n
        add([(-.040, y, .47), (-.115, y + .006, .42), (-.168, y * .8 + .020, .320), (-.165, .065 + y * .4, down + .035), (-.110, .165, down), (.0, .175, down - .020),
             (.090, .155, .122 + .006 * (3 - n)), (.130, .110, .106)], low, flat, .015, 16)
    for n, x in enumerate((-.070, -.005, .065)):
        add([(x * .5, .060, .47), (x, .150, .400), (x + .020, .172, .310), (.050 + x * .7, .172, .210), (.105 + x * .2, .140, .135), (.130, .110, .106)],
            low, [.016, .042, .042, .036, .018], .015, 12)
    # Two curtains at the sides of her forehead. Their ends turn out, next to her cheeks.
    add([(-.036, -.110, .46), (.012, -.160, .420), (.075, -.165, .378), (.128, -.145, .318), (.160, -.112, .245), (.170, -.085, .175), (.172, -.080, .112)],
        [.010, .013, .015, .016, .018, .024, .040], [.012, .034, .040, .036, .030, .020, 0], .017, 14, "Fringe")
    add([(-.036, -.130, .44), (.006, -.165, .395), (.056, -.165, .360), (.105, -.155, .326), (.140, -.135, .286), (.158, -.115, .238)],
        [.008, .011, .012, .012, .014, .020], [.008, .020, .026, .024, .016, 0], .012, 10, "Fringe")
    add([(-.040, -.110, .46), (-.075, -.155, .422), (-.120, -.150, .362), (-.155, -.118, .285), (-.168, -.090, .205), (-.172, -.080, .124)],
        [.010, .013, .015, .016, .020, .042], [.012, .034, .040, .034, .022, 0], .017, 13, "Fringe")
    return whole


def head():
    skin = champion.mouth(Part().add(body.head_part()), (.0088, .0064, .0032, 0), (-.0002, -.0028, -.0056, -.0030), (.0015, .0165, -.0020))
    skin = skin.without(lambda c, m: m == "Skin" and c[2] > max(hairline(c[1] + d) for d in (-.03, 0, .03)) + .030)
    whole = Part().add(skin, (0, 0, CHIN))
    warp(whole, female.face)
    warp(whole, grown)
    eye = body.sphere_front((EYE[0], body.EYE_Y, EYE[1]), body.EYE_BALL, [.26, .50, .72, .94, 1.15], 20, "Eye_L")
    for part in (eye, eye.mirrored(), nose(), champion.teeth_and_tongue(.004), brow(1), brow(-1), hair()):
        whole.add(part, (0, 0, CHIN))
    return whole


def lobe(middle, along, out, long, wide, high, sides=7):
    """One turn of the braid: an egg along `along`, with its strands from end to end."""
    along = unit(along)
    out = unit(out - along * (out @ along))
    side = np.cross(along, out)
    part = Part()
    first, rings = part.vert(middle - along * long, "Body"), []
    for a in (.80, 1.57, 2.34):
        rings.append([part.vert(middle - along * long * math.cos(a) + (side * math.cos(t) * wide + out * math.sin(t) * high) * math.sin(a), "Body")
                      for t in np.linspace(0, 2 * math.pi, sides, endpoint=False)])
    end = part.vert(middle + along * long, "Body")

    def uv(t, a):
        return t / sides * 4.4 * wide, -long * math.cos(a)
    for m in range(sides):
        o = (m + 1) % sides
        part.face((first, rings[0][o], rings[0][m]), "Braid", [uv(m + .5, 0), uv(m + 1, .8), uv(m, .8)])
        for a, b, x, y in ((rings[0], rings[1], .80, 1.57), (rings[1], rings[2], 1.57, 2.34)):
            part.face((a[m], a[o], b[o], b[m]), "Braid", [uv(m, x), uv(m + 1, x), uv(m + 1, y), uv(m, y)])
        part.face((rings[2][m], rings[2][o], end), "Braid", [uv(m, 2.34), uv(m + 1, 2.34), uv(m + .5, 3.14)])
    return outside(part, middle)


def outside(part, middle):
    """Turns the faces of a closed part so that they look away from its middle."""
    f = max(part.f, key=lambda f: np.linalg.norm(np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]])))
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]) @ (np.mean([part.v[i] for i in f], axis=0) - middle) < 0:
        part.f = [tuple(reversed(f)) for f in part.f]
        part.uv = [uv and uv[::-1] for uv in part.uv]
    return part


def braid(*under):
    """From behind her left ear over the shoulder to her chest, on top of her clothes."""
    trees = [tree_of(cloth) for cloth in under]
    line = spline([(.126, .104, 1.352), (.146, .070, 1.298), (.146, .014, 1.232), (.134, -.048, 1.170), (.121, -.100, 1.105), (.112, -.126, 1.035),
                   (.107, -.130, .960), (.104, -.128, .895)], 41)
    size = np.interp(np.linspace(0, 1, 41), [0, .12, .5, 1], [.030, .036, .034, .024])
    for n in range(4, 41):
        for _ in range(4):
            for tree in trees:
                near, normal, _, _ = tree.find_nearest(Vector(line[n]))
                gap = (Vector(line[n]) - near).dot(normal)
                if gap < size[n] * .86:
                    line[n] += np.array(normal) * (size[n] * .86 - gap)
    for _ in range(6):
        line[1:-1] = line[1:-1] * .5 + (line[:-2] + line[2:]) * .25
    way = np.gradient(line, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    # Away from the neck above, and forward on the chest.
    front = smooth(1.19, 1.08, line[:, 2])[:, None]
    out = np.column_stack([line[:, 0], line[:, 1] - .012, np.zeros(41)]) * (1 - front) + np.array([.02, -.10, .01]) * front
    length = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])

    def at(d):
        return [np.array([np.interp(d, length, a[:, k]) for k in range(3)]) for a in (line, way, out)] + [float(np.interp(d, length, size))]

    whole, d, n = Part(), .012, 0
    while d < length[-1] - .010:
        p, along, o, r = at(d)
        o = unit(o - along * (o @ along))
        side = np.cross(along, o) * (1 if n % 2 else -1)
        whole.add(lobe(p + side * r * .40, along * .80 - side * .62, o + side * .25, r * 1.02, r * .60, r * .74))
        d, n = d + r * .58, n + 1
    print("turns of the braid", n)
    # Inside, and from far away the whole braid.
    core, last = Part(), None
    for d in np.linspace(0, length[-1], 12):
        p, along, o, r = at(d)
        o = unit(o - along * (o @ along))
        side = np.cross(along, o)
        ring = [(core.vert(p + (side * math.cos(t) * .84 + o * math.sin(t) * .66) * r, "Body"), t * r, d) for t in np.linspace(0, 2 * math.pi, 7)[:-1]]
        for m in range(6 if last else 0):
            k = (m + 1) % 6
            core.face((last[m][0], last[k][0], ring[k][0], ring[m][0]), "Core", [(m * .02, last[m][2]), (m * .02 + .02, last[m][2]), (m * .02 + .02, d), (m * .02, d)])
        last = ring
    f = core.f[30]
    if np.cross(core.v[f[1]] - core.v[f[0]], core.v[f[2]] - core.v[f[0]]) @ (np.mean([core.v[i] for i in f], axis=0) - at(length[-1] * 5.5 / 11)[0]) < 0:
        core.f, core.uv = [f[::-1] for f in core.f], [uv[::-1] for uv in core.uv]
    whole.add(core)
    p, along, o, r = at(length[-1])
    whole.add(turned([(0, -.008), (r * .80, -.008), (r * .98, 0), (r * .80, .008), (0, .008)], p, along, 10, ["Tie"] * 4, "Body"))
    for turn in (-.9, 0, .9):
        side = np.cross(along, unit(o))
        tip = p + along * .078 + side * turn * .020 + unit(o) * .008 * (turn == 0)
        whole.add(man.lock([p, p + along * .030 + side * turn * .018, p + along * .056 + side * turn * .022, tip], [.010, .020, .016, 0], .014, 6, "Tuft",
                           lambda q: o, 6, group="Body"))
    return whole


# ---------------------------------------------------------------- clothes

def opening(z):
    """Half the width of the open part of the anorak."""
    return OPEN_WIDE * np.clip((z - OPEN_LOW) / (OPEN_HIGH - OPEN_LOW), 0, 1)


def anorak(skin):
    """Loose, down to her hips, with cuffs that keep the wind out."""
    def keep(c):
        return c[2] > .628 and c[2] < 1.112 and not man.is_hand(c) or (abs(c[0]) > .2 and c[2] > .5 and not man.is_hand(c))

    def thick(p):
        if abs(p[0]) > .19:
            r = man.reach(p)
            cuff = float(smooth(man.ARM - .046, man.ARM - .026, r))
            return .0150 + .0070 * float(smooth(man.ARM - .18, man.ARM - .07, r)) * (1 - cuff) - .0040 * cuff
        inside = float(smooth(-.012, .008, opening(p[2]) - abs(p[0]))) * (p[1] < 0) * (p[2] > OPEN_LOW)
        belt = math.exp(-((p[2] - BELT) / .026) ** 2)
        return (.0150 + .0150 * float(smooth(.80, .68, p[2])) + .0040 * math.exp(-((p[2] - .655) / .012) ** 2) - .0070 * belt) * (1 - inside) + .0035 * inside
    return man.garment(skin, keep, "Anorak", thick)


def belt(cloth):
    """Of leather, with a brass buckle and a pouch on her left."""
    tree, part, count = tree_of(cloth), Part(), 28

    def at(angle, z, away):
        way = np.array([math.sin(angle), -math.cos(angle), 0])
        # The sleeves are outside of .2.
        hit = tree.ray_cast(Vector(way * .19 + (0, 0, z)), Vector(-way))[0]
        return np.array(hit) + way * away
    last = None
    for n in range(count + 1):
        a = 2 * math.pi * (n % count) / count
        if n < count:
            ring = [part.vert(at(a, BELT + h, away), "Body") for h, away in ((-.0165, -.004), (-.0150, .0055), (.0150, .0055), (.0165, -.004))]
            first = ring if n == 0 else first
        else:
            ring = first
        if last:
            for m in range(3):
                part.face((last[m], ring[m], ring[m + 1], last[m + 1]), "Belt", [(k * .024, h * .011) for k, h in ((n - 1, m), (n, m), (n, m + 1), (n - 1, m + 1))])
        last = ring
    part.add(body.rounded_box(at(0, BELT, .0065), (.0235, .0055, .0205), (4, 2, 4), 5, None, "Buckle", "Body"))
    a = math.radians(70)
    spot, c, s = at(a, BELT - .012, .012), math.cos(a), math.sin(a)
    pouch = body.rounded_box((0, 0, 0), (.032, .016, .036), (4, 2, 5), 5, None, "Pouch", "Body")
    pouch.v = [np.array([q[0] * c - q[1] * s, q[0] * s + q[1] * c, q[2]]) + spot for q in pouch.v]
    part.add(pouch)
    return part, at


def rope(at):
    """A coil of climbing rope that hangs from the belt behind her right hip."""
    part, a = Part(), math.radians(-146)
    way = np.array([math.sin(a), -math.cos(a), 0])
    side = np.array([math.cos(a), math.sin(a), 0])
    top = at(a, BELT - .010, .016)
    sides, count = 6, 14
    for n, (wide, high, out, turn) in enumerate(((.046, .070, .000, .0), (.050, .078, .013, .10), (.043, .066, .024, -.08))):
        middle = top + way * out - np.array([0, 0, high - .012])
        rows = []
        for k in range(count):
            t = 2 * math.pi * k / count
            radial = side * math.cos(t + turn) * wide + np.array([0, 0, 1]) * math.sin(t) * high
            r = unit(radial)
            rows.append([part.vert(middle + radial + (r * math.cos(b) + way * math.sin(b)) * .0078, "Body") for b in np.linspace(0, 2 * math.pi, sides, endpoint=False)])
        for k in range(count):
            p, q = rows[k], rows[(k + 1) % count]
            for m in range(sides):
                o = (m + 1) % sides
                part.face((p[m], p[o], q[o], q[m]), "Rope", [(j * .0082, i * .028) for i, j in ((k, m), (k, m + 1), (k + 1, m + 1), (k + 1, m))])
        f = part.f[-1]
        ring = np.mean([part.v[i] for i in rows[-1]], axis=0)
        if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]) @ (np.mean([part.v[i] for i in f], axis=0) - ring) < 0:
            size = count * sides
            part.f[-size:] = [x[::-1] for x in part.f[-size:]]
            part.uv[-size:] = [x[::-1] for x in part.uv[-size:]]
    # The loop that holds the coil.
    part.add(body.rounded_box(top + way * .011 - (0, 0, .004), (.0125, .0125, .020), (2, 2, 3), 4, lambda p, q: way * q[1] * 1.9 - side * q[0] + np.array([0, 0, q[2]]), "Strap", "Body"))
    return part


def hood():
    """Down on her back, open at the top."""
    part, count, sides = Part(), 20, 10
    last = None
    for a in np.linspace(-2.62, 2.62, count):
        back = float(smooth(2.3, .5, abs(a)))
        way = np.array([math.sin(a), math.cos(a), 0])
        high, deep = .017 + .036 * back, .016 + .030 * back
        p = np.array([0, .012, 1.108 + .050 * (1 + math.cos(a)) / 2]) + way * (.080 + .010 * abs(math.sin(a))) + way * deep * .62 - (0, 0, high * .42 * back)
        ring = []
        for t in np.linspace(0, 2 * math.pi, sides, endpoint=False):
            dent = 1 - .62 * back * math.exp(-((t - 1.75) / .62) ** 2)
            low = 1 + .22 * back * max(-math.sin(t), 0)
            ring.append(part.vert(p + way * math.cos(t) * deep * dent + np.array([0, 0, 1]) * math.sin(t) * high * dent * low, "Body"))
        if last:
            for m in range(sides):
                o = (m + 1) % sides
                part.face((last[m], ring[m], ring[o], last[o]), "Hood", [(n * .034, k / sides) for n, k in ((a, m), (a + .276, m), (a + .276, m + 1), (a, m + 1))])
        else:
            part.face(ring, "Hood", [(0, .75)] * sides)
        last = ring
    part.face(last[::-1], "Hood", [(0, .75)] * sides)
    f = part.f[1 + 9 * sides]
    c = np.mean([part.v[i] for i in f], axis=0)
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]) @ (c - np.array([0, .12, c[2]])) < 0:
        part.f, part.uv = [f[::-1] for f in part.f], [uv[::-1] for uv in part.uv]
    return part


def cords(chest):
    """They close the hood. One hangs lower than the other, and each has a knot."""
    part = Part()
    for side, low in ((1, .972), (-1, .945)):
        line = [(side * .050, 1.098), (side * .046, 1.060), (side * .043, 1.020), (side * .042, low)]
        part.add(ribbon(line, .0034, .0055, "Cord", chest))
        part.add(body.rounded_box(chest.at(side * .042, low - .004, .003), (.0066, .0060, .0090), 2, 2.2, None, "Cord", "Body"))
    return part


def shirt(skin):
    return man.garment(skin, lambda c: 1.03 < c[2] < 1.150 and abs(c[0]) < .11 and c[1] < .02, "Tee", lambda p: .0045 if p[2] > 1.05 else .0025)


def shorts(skin):
    """Wide legs with a fold at the hem, a hand above the knee."""
    cloth = man.garment(skin, lambda c: .440 < c[2] < .69 and abs(c[0]) < .19, "Shorts",
                        lambda p: .0090 + .0150 * float(smooth(.62, .47, p[2])) + .0045 * float(smooth(.490, .478, p[2])))
    for i, p in enumerate(cloth.v):
        if p[2] < .56:
            cloth.v[i] = np.array([math.copysign(max(abs(p[0]), .005), p[0]), p[1], p[2]])
    return cloth


def socks(skin):
    """Of thick wool, turned over at the top."""
    cut = skin.without(lambda c, m: not (.095 < c[2] < .262 and abs(c[0]) < .21))
    tree = tree_of(skin)
    for i in border(cut):
        if cut.v[i][2] > .19:
            cut.v[i] = np.array(tree.find_nearest(Vector((cut.v[i][0], cut.v[i][1], .248)))[0]) * (1, 1, 0) + (0, 0, .248)
    return man.garment(cut, lambda c: True, "Sock",
                       lambda p: .0100 + .0080 * float(smooth(.196, .208, p[2])) + .0060 * math.exp(-((p[2] - .150) / .018) ** 2))


def boots(skin):
    """Heavy ones, with a sole that is wider than the boot."""
    boot = man.garment(skin, lambda c: c[2] < .122 and abs(c[0]) < .25, "Boot",
                       lambda p: .0125 + .0065 * float(smooth(-.08, -.14, p[1])) + .0060 * float(smooth(.09, .12, p[2])) + .0035 * float(smooth(.030, .016, p[2])))
    for i, p in enumerate(boot.v):
        boot.v[i] = np.array([p[0], p[1], max(p[2], 0.0)])
    for n, f in enumerate(boot.f):
        if np.mean([boot.v[i][2] for i in f]) < .006:
            boot.mat[n] = "Sole"
    return boot


def explorer():
    skin = from_blend(female.FEMALE)
    coat, under = anorak(skin), shirt(skin)
    chest, back = Chest(coat, under), hood()
    strap, at = belt(coat)
    parts = {"anorak": coat, "shirt": under, "belt": strap, "rope": rope(at), "hood": back, "cords": cords(chest), "shorts": shorts(skin), "socks": socks(skin),
             "boots": boots(skin), "braid": braid(coat, back)}
    # What the clothes cover is left out.
    parts["skin"] = skin.without(lambda c, m: c[2] > 1.312 or not (
        c[2] > 1.130 or man.is_hand(c) or (abs(c[0]) > .3 and man.reach(c) > man.ARM - .04) or (.215 < c[2] < .500 and abs(c[0]) < .19)))
    whole = head()
    print("head", whole.triangles(), {name: part.triangles() for name, part in parts.items()})
    for part in parts.values():
        whole.add(part)
    return without_twists(whole)
