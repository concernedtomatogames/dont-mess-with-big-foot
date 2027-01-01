"""The shapes of the Rocker: a blond pompadour, a varsity jacket, jeans with their legs turned up and two-colored shoes.

He is made on BodyTemplate.blend. Parts of the head are measured from the chin until the end. Meters, Z up, he faces -Y and his left
is +X. No hat fits over his hair, so it has an expression of its own, UnderHat, that presses it flat.
"""
import math
import os
import sys

import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [os.path.join(HERE, "..", one) for one in ("Adventurer", "Birdwatcher", "DiscoChampion", "Explorer", "Painter")]
import adventurer as man  # noqa: E402
import body_template as body  # noqa: E402
import champion  # noqa: E402
import painter  # noqa: E402
from birdwatcher import tree_of  # noqa: E402
from body_template import CHIN, EYE, Part, face_y, on_head, smooth, spline, without_twists  # noqa: E402
from champion import outwards  # noqa: E402

UNDER_HAT = "UnderHat"


# ---------------------------------------------------------------- face

def nose():
    """Straight, with a square tip."""
    def shape(p, q):
        t = (1 - p[2]) / 2
        return np.array([q[0] * (.60 + .36 * t), q[1] * (.54 + .40 * t) - .010 * t, q[2]])
    y = float(face_y(0, .178))
    return body.rounded_box((0, y + .004, .177), (.0325, .043, .0500), (6, 5, 6), 3.8, shape, "Nose", open_back=True)


def brow(side):
    """Thick and straight. Calm, he raises the left one: he has practiced it."""
    part = body.rounded_box((0, 0, 0), (.0490, .0095, .0112), (9, 2, 3), 3.0, None, "Brow", open_back=True)
    for i, q in enumerate(part.v):
        u = q[0] / .0500
        x = .0925 + q[0]
        z = .2800 + q[2] * (1 - .36 * u) - .0085 * (u - .30) ** 2 + .0030 * u
        part.v[i] = np.array([x, float(face_y(x, z)) + q[1] + .001, z])
    part.uv = [[(part.v[i][2] - part.v[i][0] * .35, part.v[i][0]) for i in f] for f in part.f]
    for i, p in enumerate(part.v):
        inner, outer = 1 - float(smooth(.03, .13, p[0])), float(smooth(.05, .12, p[0]))

        def moved(up):
            return p[0], p[1] + float(face_y(p[0], p[2] + up)) - float(face_y(p[0], p[2])), p[2] + up
        part.key("Fear", i, moved(.010 + .026 * inner))
        part.key("Calm", i, moved(.013 + .008 * outer if side > 0 else -.006))
    return part if side > 0 else part.mirrored()


# ---------------------------------------------------------------- hair

def hairline(y):
    """Above this height there is hair. His ears are free."""
    return np.interp(y, [-.16, -.130, -.105, -.075, -.03, .040, .062, .17], [.374, .364, .330, .262, .242, .236, .140, .080])


def height(p):
    """How much hair there is at a place of his head: everything goes up in front."""
    top, front = float(smooth(.325, .400, p[2])), float(smooth(.080, -.090, p[1]))
    side = 1 - .62 * min(abs(p[0]) / .140, 1) ** 2.4
    return .012 + top * side * (.022 + .062 * front)


def lifted(p, flat, share=1.0, more=0.0):
    """The place of hair above a point of his head. It goes more up than forward."""
    if flat:
        return p + outwards(p) * (.011 * min(share, 1) + more)
    up = height(p) * share
    return p + outwards(p) * (up + more) + np.array([0, .10, .42]) * max(up - .014, 0)


def combed(flat):
    """All of his hair, as he wants it or under a hat. Both have the same points."""
    count = 30
    whole = champion.shell(hairline, lambda p: 0, count, 12, "Hair")
    last = len(whole.v) - count     # the edge goes into the skin
    for i in range(last):
        whole.v[i] = lifted(whole.v[i], flat, .96)

    def add(points, share, widths, thick, steps, mat="Lock", sides=6, more=.003, hollow=True):
        line = on_head(spline(points, steps))
        share = np.interp(np.linspace(0, 1, steps), np.linspace(0, 1, len(share)), share)
        made = [lifted(q, flat, one, more) for q, one in zip(line, share)]
        whole.add(lock(made, widths, thick, mat, sides, hollow=hollow))

    # The big wave: from the forehead up, over the top and down to his neck.
    for n, x in enumerate((-.112, -.076, -.038, 0, .038, .076, .112)):
        bend = .012 * math.sin(n * 1.7)
        add([(x, -.158, .372), (x * 1.0, -.156, .398), (x * .98 + bend, -.130, .432), (x * .94 + bend, -.060, .455), (x * .86, .020, .455), (x * .74, .095, .440),
             (x * .58, .155, .370), (x * .40, .172, .270), (x * .25, .172, .175)],
            [.10, .74, 1.0, 1.02, 1.02, 1.02, 1.0, 1.0, .9], [.016, .027, .032, .032, .031, .029, .026, .022, 0], .0125, 19, "Quiff", 6, -.002, abs(x) < .1)     # the last ones are seen from the side
    for side in (1, -1):
        # The sides go back, and meet behind like the tail of a duck.
        for n, (z, back) in enumerate(((.352, .300), (.318, .255), (.284, .205), (.256, .160))):
            add([(side * .148, -.108 + .016 * n, z - .004), (side * .165, -.060 + .014 * n, z + .008), (side * .166, .020, z + .004), (side * .150, .100, z - .020),
                 (side * .085, .165, (z + back) / 2), (side * .004, .175, back)], [.5, 1, 1, 1, 1, 1], [.009, .021, .024, .024, .022, 0], .0085, 11)
        add([(side * .156, .058, .215), (side * .148, .098, .180), (side * .100, .158, .140), (side * .020, .175, .108)], [.6, 1, 1, 1], [.010, .024, .026, 0], .0085, 8)
        add([(side * .162, -.066, .292), (side * .164, -.060, .245), (side * .164, -.054, .205), (side * .160, -.048, .172)], [.9, .9, .8, .5], [.018, .021, .016, 0], .0070, 7)
    # One curl always falls on his forehead. That took the longest.
    root = lifted(on_head([(.012, -.158, .392)])[0], flat, .80)
    made = [root, root + (.012, -.005, -.020), (.041, -.190, .348), (.036, -.179, .324), (.017, -.177, .320), (.012, -.181, .335)] if not flat else \
           [root, root + (.010, -.004, -.018), (.041, -.182, .346), (.036, -.178, .323), (.017, -.177, .319), (.012, -.181, .334)]
    whole.add(lock(spline(made, 15), [.010, .012, .011, .009, .006, 0], .0065, "Curl", 6, lambda p: np.array([0, -1.0, .2])))
    return whole


def lock(line, widths, thick, mat, sides, out=outwards, hollow=True):
    """Like the one of the Adventurer, but through points that are already smooth."""
    return man.lock(line, widths, thick, len(line), mat, lambda p: out(p), sides, hollow=hollow)


def hair():
    """His hair with its flat version as an expression."""
    whole, flat = combed(False), combed(True)
    if whole.f != flat.f:
        raise SystemExit("Flat, his hair has other faces")
    for i, p in enumerate(flat.v):
        whole.key(UNDER_HAT, i, p)
    return whole


def head():
    skin = champion.mouth(Part().add(body.head_part()), (.0092, .0068, .0034, 0), (-.0002, -.0026, -.0052, -.0028), (.0020, .0125, .0060))
    skin = skin.without(lambda c, m: m == "Skin" and c[2] > max(hairline(c[1] + d) for d in (-.03, 0, .03)) + .032)
    whole = Part().add(skin).add(nose()).add(champion.teeth_and_tongue(.004))
    ear = body.ear_part()
    for one in (ear, ear.mirrored(), brow(1), brow(-1), hair()):
        whole.add(one)
    champion.slimmer(whole)
    ball = body.sphere_front((EYE[0], body.EYE_Y, EYE[1]), body.EYE_BALL, [.26, .50, .72, .94, 1.15], 20, "Eye_L")
    whole.add(ball).add(ball.mirrored())
    return Part().add(whole, (0, 0, CHIN))


# ---------------------------------------------------------------- clothes

def collar(cloth):
    """Knitted, and it stands. It is open in front."""
    part, last, count, tree = Part(), None, 25, tree_of(cloth)

    def over(p, way, r):
        """Outside of the jacket, but not as far as his shoulders."""
        hit = tree.ray_cast(Vector(p + way * .135), Vector(-way), .06)[0]
        return max(r, np.linalg.norm(np.array(hit) - p) + .005) if hit else r

    for n, a in enumerate(np.linspace(.66, 2 * math.pi - .66, count)):
        way = np.array([math.sin(a), -math.cos(a), 0])
        behind = (1 - math.cos(a)) / 2
        middle = np.array([0, .012, 1.095 + .026 * behind])
        end = .55 if n in (0, count - 1) else 1     # its ends are round
        ring = [part.vert(middle + (0, 0, z) + way * (over(middle + (0, 0, z), way, r) if r > .1 else r), "Body") for r, z in ((.112, -.012), (.111, .010 * end), (.101, .040 * end), (.096, .044 * end), (.090, .038 * end), (.090, -.010))]
        if last:
            for m in range(5):
                f = (last[m], ring[m], ring[m + 1], last[m + 1])
                part.face(f, "Collar", [(i * .023, h * .018) for i, h in ((n - 1, m), (n, m), (n, m + 1), (n - 1, m + 1))])
        else:
            part.face(ring, "Collar", [(0, .018)] * 6)
        last = ring
    part.face(last[::-1], "Collar", [(0, .018)] * 6)
    f = part.f[1 + 5 * 10 + 1]
    c = np.mean([part.v[i] for i in f], axis=0)
    if np.cross(part.v[f[1]] - part.v[f[0]], part.v[f[2]] - part.v[f[0]]) @ (c - np.array([0, .012, c[2]])) < 0:
        part.f, part.uv = [f[::-1] for f in part.f], [uv[::-1] for uv in part.uv]
    return part


def jeans(skin):
    cloth = man.garment(skin, lambda c: .108 < c[2] < .69 and abs(c[0]) < .19, "Jeans", lambda p: .0090 + .0035 * float(smooth(.40, .20, p[2])))
    for i, p in enumerate(cloth.v):
        cloth.v[i] = np.array([p[0], p[1], max(p[2], .135)])
    return cloth


def rocker():
    skin = champion.template_body()
    jacket, tee, trousers = champion.jacket(skin), champion.shirt(skin), jeans(skin)
    tee.mat = ["Tee"] * len(tee.f)
    parts = {"jacket": jacket, "tee": tee, "collar": collar(jacket), "jeans": trousers, "turn-ups": painter.turn_ups(trousers, .112, .164, .0060, "Cuff", (.0875, .011), .172),
             "socks": painter.socks(skin), "shoes": painter.sneakers(skin)}
    parts["skin"] = skin.without(lambda c, m: c[2] > 1.312 or not (c[2] > 1.130 or man.is_hand(c) or (abs(c[0]) > .3 and man.reach(c) > man.ARM - .05)))
    whole = head()
    print("head", whole.triangles(), {name: part.triangles() for name, part in parts.items()})
    for part in parts.values():
        whole.add(part)
    return without_twists(whole)
