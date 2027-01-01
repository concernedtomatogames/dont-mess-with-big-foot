"""Bigfoot's garden: two beds between logs with cabbages, carrots, pumpkins, tomatoes and sunflowers, and a crooked fence that
keeps nobody out. He stands in front of it, at +z. Coordinates are Unity's, and the ground is at 0."""
import math

from mathutils import Matrix, Vector

import sheets
from kit import Kit, clamp, luck, rough, smooth
from things import AHEAD, RIGHT, THINGS, UP, around, sheet

WIDE, NEAR, FAR = 2.5, 1.55, -1.55      # half its width, and where it starts and ends
BEDS = ((.62, 1.02, .16), (-.62, 1.10, .20))    # the middle of each bed, how deep it is, and how high its soil


def soil_at(bed, x, z):
    """The height of the soil: two long ridges in each bed, never the same."""
    middle, deep, high = BEDS[bed]
    across = (z - middle) / (deep / 2)
    edge = (1 - clamp(abs(x) / (WIDE - .12)) ** 10) * (1 - clamp(abs(across)) ** 6)
    return .05 + (high + .035 * math.cos(across * math.pi * 2 + math.pi) + .03 * rough(x * 2.3, z * 2.7, bed)) * edge


def beds(kit):
    columns, rows, tile = (16, 7, 4) if kit.fine else (6, 4, 2)
    for bed, (middle, deep, _) in enumerate(BEDS):
        made = []
        for i in range(columns + 1):
            x = -WIDE + .06 + (2 * WIDE - .12) * i / columns
            line = []
            for j in range(rows + 1):
                z = middle + deep * (j / rows - .5)
                e = .03
                normal = Vector((soil_at(bed, x - e, z) - soil_at(bed, x + e, z), 2 * e, soil_at(bed, x, z - e) - soil_at(bed, x, z + e)))
                line.append((kit.vertex((x, soil_at(bed, x, z), z), normal), # The paint goes forth and back, so that its clods stay small and have no seam.
                             sheets.patch_uv("soil", abs((i / tile + 1) % 2 - 1), .02 + .96 * j / rows)))
            made.append(line)
        for a, b in zip(made, made[1:]):
            for j in range(rows):
                ring = [a[j], b[j], b[j + 1], a[j + 1]]
                kit.face([one[0] for one in ring], [one[1] for one in ring], THINGS)
        # Crooked logs around it, one end over the other.
        front, back = middle + deep / 2, middle - deep / 2
        kit.log((-WIDE - .22, .10, front + .03), (WIDE + .16, .11, front - .02), .115, .10, bend=.04, step=1.3)
        kit.log((-WIDE - .12, .10, back - .02), (WIDE + .24, .10, back + .03), .105, .115, bend=.04, step=1.3)
        for side in (-1, 1):
            kit.log((side * WIDE, .15, back - .14), (side * (WIDE + .03), .16, front + .17), .095, .10, bend=.02, step=1.3)


def leaf(kit, root, way, long, wide, lift, droop, paint="leaf", twist=0.0, back=True, steps=3):
    """A bent leaf from its root. lift is how much it goes up at first, and droop how much it falls at the end."""
    way = Vector(way).normalized()
    side = way.cross(UP).normalized()
    side = (side * math.cos(twist) + UP * math.sin(twist)).normalized()
    steps = steps if kit.fine else 2
    rows = []
    for i in range(steps + 1):
        t = i / steps
        half = wide * (math.sin(math.pi * clamp(t * .80 + .14)) ** .8 if i < steps else .12) / 2
        middle = Vector(root) + way * long * t + UP * (lift * math.sin(t * math.pi * .6) - droop * t * t)
        cup = UP * half * .35
        rows.append([middle - side * half + cup, middle, middle + side * half + cup] if kit.fine else [middle - side * half, middle + side * half])
    sheet(kit, rows, (paint, 0, 1, 0, 1), UP, (paint, 0, 1, 0, .8) if back else None)


def cabbage(kit, x, z, size, seed):
    at = Vector((x, soil_at(0, x, z) + .03, z))
    for k in range(7 if kit.fine else 4):
        c, s = around(k, 7 if kit.fine else 4, luck(seed))
        leaf(kit, at + Vector((c, 0, s)) * .05 * size, (c, 0, s), .25 * size, .27 * size, .15 * size, .04 * size, "leaf", steps=2)
    for k in range(5 if kit.fine else 0):
        c, s = around(k, 5, luck(seed, 2))
        leaf(kit, at + Vector((c, .3, s)) * .07 * size, (c, 0, s), .13 * size, .20 * size, .19 * size, -.02, "leafLight", steps=2)
    kit.pillow(at + UP * .11 * size, (.125 * size, .115 * size, .125 * size), ("leafLight", 0, 1, .35, 1), 2.2, Matrix.Rotation(seed, 3, "Y"), across=8, rows=6)


def carrots(kit, x, z, seed):
    at = Vector((x, soil_at(0, x, z), z))
    kit.lathe([(.040, -.02), (.044, .03), (.026, .052), (0, .055)], at, (.15 * rough(seed), 1, .15 * rough(seed, 2)), 6 if kit.fine else 4, ("carrot", 0, 1, .5, 1))
    for k in range(5 if kit.fine else 3):
        c, s = around(k, 5 if kit.fine else 3, luck(seed))
        leaf(kit, at + UP * .05, (c, 0, s), .17 + .05 * luck(seed, k), .065, .27 + .06 * luck(seed, k, 2), .06, "leafLight" if k % 2 else "leaf", steps=2)


def pumpkin(kit, x, z, size, seed):
    at = Vector((x, soil_at(1, x, z) - .02, z))
    lean = Vector((.25 * rough(seed), 1, .25 * rough(seed, 3))).normalized()
    sides = 12 if kit.fine else 7
    turn = UP.rotation_difference(lean).to_matrix()
    profile = [(.05, .0), (.17, .03), (.225, .11), (.215, .20), (.13, .262), (.035, .245)] if kit.fine else [(.05, 0), (.225, .10), (.16, .25), (.03, .25)]
    rings = []
    for i, (r, y) in enumerate(profile):
        ring = []
        for k in range(sides + 1):
            c, s = around(k % sides, sides)
            groove = 1 - .10 * (k % 2) * (kit.fine and 0 < i < len(profile) - 1)
            out = Vector((c, (y - .12) / .16, s)).normalized()
            ring.append((kit.vertex(at + turn @ Vector((r * c * groove, y, r * s * groove)) * size, turn @ out, .86 if k % 2 and kit.fine else 1.06),
                         sheets.patch_uv("pumpkin", k / sides, .05 + .9 * i / (len(profile) - 1))))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(sides):
            ring = [a[k], a[k + 1], b[k + 1], b[k]]
            kit.face([one[0] for one in ring], [one[1] for one in ring], THINGS)
    top = at + turn @ Vector((0, .235, 0)) * size
    kit.tube([top, top + lean * .05 * size, top + lean * .09 * size + RIGHT * .04 * size], [.034 * size, .020 * size, .024 * size], ("stalk", 0, 1, 0, 1), sides=5)


def vine(kit, points, seed):
    kit.tube(points, .013, ("stalk", 0, 1, 0, 1), sides=4 if kit.fine else 3)
    for k, point in enumerate(points[1:]):
        c, s = around(k, 3, luck(seed, k))
        leaf(kit, Vector(point), (c, 0, s), .22, .25, .12, .05, "leaf", steps=2)


def tomato(kit, x, z, seed):
    at = Vector((x, soil_at(1, x, z), z))
    high = 1.25 + .12 * rough(seed)
    kit.board([at - UP * .05, at + Vector((.05 * rough(seed, 2), high, .04 * rough(seed, 3)))], RIGHT, AHEAD, .045, .04, bevel=.008)
    stem = [at + Vector((.05 * math.cos(t * 9 + seed), high * .9 * t, .05 * math.sin(t * 9 + seed) + .03)) for t in (k / 5 for k in range(6))]
    kit.tube(stem, [.016, .015, .013, .012, .010, .007], ("stalk", 0, 1, 0, 1), sides=4 if kit.fine else 3)
    for k in range(9 if kit.fine else 5):
        t = .18 + .80 * k / (9 if kit.fine else 5)
        angle = k * 2.39996 + seed
        root = at + Vector((0, high * .9 * t, .03))
        leaf(kit, root, (math.cos(angle), 0, math.sin(angle)), .28 - .10 * t, .25 - .06 * t, .07, .13, "leaf" if k % 3 else "leafLight", steps=2)
    for k in range(6 if kit.fine else 3):
        t = .22 + .62 * k / (6 if kit.fine else 3)
        angle = k * 2.39996 * 1.3 + seed + 1
        r = .050 + .012 * luck(seed, k)
        place = at + Vector((.115 * math.cos(angle), high * .9 * t - .03, .115 * math.sin(angle) + .03))
        kit.pillow(place, (r, r * .88, r), ("tomato", 0, 1, 0, 1), 2, across=6, rows=4)


def sunflower(kit, x, z, high, seed):
    at = Vector((x, soil_at(1, x, z), z))
    lean = Vector((.10 * rough(seed), 0, .06))
    points = [at + lean * t * t + UP * high * t for t in (0, .35, .7, .94)]
    points.append(points[-1] + Vector((0, .05, .06)))
    kit.tube(points, [.026, .022, .019, .017, .018], ("stalk", 0, 1, 0, 1), sides=5 if kit.fine else 3)
    for k in range(4 if kit.fine else 2):
        angle = k * 2.39996 + seed
        leaf(kit, at + lean * (.2 + .17 * k) ** 2 + UP * high * (.2 + .17 * k), (math.cos(angle), 0, math.sin(angle)), .30, .22, .10, .14, "leaf", steps=2)
    # The head looks at whoever waters it, and a little down.
    way = Vector((.25 * rough(seed, 5), -.12, 1)).normalized()
    side = UP.cross(way).normalized()
    up = way.cross(side)
    face = points[-1] + way * .03
    size = .150 + .02 * rough(seed, 7)
    count = 13 if kit.fine else 8
    for k in range(count):
        c, s = around(k, count, .3 * rough(seed, k))
        out = side * c + up * s
        across = side * -s + up * c
        long = size * (2.0 + .22 * rough(seed * 2, k))
        half = size * .27 * (13 / count)
        tip = face + out * long - way * (.02 + .02 * (k % 2))
        rows = [[face + out * size * .8 - across * half * .7, face + out * size * .8 + across * half * .7],
                [face + out * long * .74 - across * half + way * .012, face + out * long * .74 + across * half + way * .012], [tip - across * .004, tip + across * .004]]
        sheet(kit, rows, ("petal", 0, 1, 0, 1), way, ("petal", 0, 1, 0, .7))
    sides = 12 if kit.fine else 7
    middle = (kit.vertex(face + way * .045, way), sheets.patch_uv("seeds", .5, .5))
    ring = [(kit.vertex(face + (side * c + up * s) * size + way * .012, way + (side * c + up * s) * .8), sheets.patch_uv("seeds", .5 + .5 * c, .5 + .5 * s))
            for c, s in (around(k, sides) for k in range(sides))]
    for a, b in zip(ring, ring[1:] + ring[:1]):
        kit.face([middle[0], a[0], b[0]], [middle[1], a[1], b[1]], THINGS)
    kit.lathe([(.02, 0), (size * .8, .030)], face - way * .03, way, 7 if kit.fine else 5, ("stalk", 0, 1, 0, 1))


def fence(kit):
    """Behind the garden and a little along its sides. Nobody measured anything."""
    line = [(-WIDE - .40, .55), (-WIDE - .42, -.65), (-WIDE - .36, FAR - .22), (-1.0, FAR - .30), (.7, FAR - .24), (WIDE + .36, FAR - .28), (WIDE + .42, -.60), (WIDE + .38, .45)]
    posts = []
    for k, (x, z) in enumerate(line):
        high = .95 + .14 * rough(k * 2.3)
        top = Vector((x + .07 * rough(k, 2), high, z + .07 * rough(k, 3)))
        kit.log((x, -.15, z), top, .072, .062, bend=.02, step=1.5, sides=6 if kit.fine else 4, seam=Vector((0, 0, -1)))
        posts.append((Vector((x, 0, z)), high))
        if k in (2, 4):
            # His empty cups, to dry.
            kit.lathe([(.082, -.075), (.088, -.07), (.062, .10), (.056, .108), (0, .108)], top, (.12, 1, .1), 10 if kit.fine else 6, ("bezel", 0, 1, .2, .8))
            kit.lathe([(.092, -.085), (.094, -.055), (.086, -.05)], top, (.12, 1, .1), 10 if kit.fine else 6, material="Autumn_Yogurt")
    for k, ((a, high), (b, other)) in enumerate(zip(posts, posts[1:])):
        for number, share in enumerate((.42, .80)):
            if (k, number) == (4, 1):
                # Somebody climbed over this one.
                kit.board([a + UP * .74, b + UP * .10 - (b - a) * .08], UP, (a - b).cross(UP), .10, .035, uneven=.012, bevel=.008)
                continue
            out = (b - a).normalized() * .12
            kit.board([a - out + UP * (high * share + .04 * rough(k, number)), b + out + UP * (other * share + .05 * rough(k, number, 5))], UP, (a - b).cross(UP), .10, .035,
                      uneven=.012, bevel=.008)


def make(fine=True):
    kit = Kit(fine)
    beds(kit)
    for k in range(5):
        cabbage(kit, -2.05 + .60 * k, .80 + .05 * rough(k, 9), 1.0 + .16 * rough(k * 1.7), k + 1)
    for k in range(6):
        carrots(kit, -2.2 + .43 * k, .36 + .03 * rough(k, 4), k + 11)
    for k in range(5):
        # A cabbage between the carrots and the end of the bed was eaten: only carrots grow there.
        carrots(kit, .95 + .33 * k, .84 + .04 * rough(k, 6), k + 31)
    for k, (x, z, size) in enumerate(((1.35, -.42, 1.25), (1.95, -.60, .9), (.80, -.66, 1.0))):
        pumpkin(kit, x, z, size, k + 2)
    vine(kit, [(x, soil_at(1, x, z) + .03, z) for x, z in ((.55, -.45), (.95, -.34), (1.1, -.72), (1.65, -.74), (1.72, -.36), (2.15, -.34))], 3)
    for k, x in enumerate((-2.05, -1.35, -.65, .0)):
        tomato(kit, x, -.45 + .04 * rough(k, 8), k * 1.9 + 1)
    for k, (x, high) in enumerate(((-1.75, 1.72), (-1.0, 1.98), (-.25, 1.80), (.55, 2.06), (1.25, 1.66), (1.95, 1.90))):
        sunflower(kit, x, -.98 + .05 * rough(k, 2), high, k * 2.7 + 4)
    fence(kit)
    return kit
