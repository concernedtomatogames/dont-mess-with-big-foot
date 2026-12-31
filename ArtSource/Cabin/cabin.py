"""The shape of Bigfoot's cabin: walls of crooked logs, a mossy roof of uneven boards, a porch, a stone chimney, and what he
did to it. The front, with the door, looks to -z. Its places are repeated in the colliders of ForestBuilder.cs.

Height 0 is a little under the grass around it. The path and the soil below the cabin are SOIL, a little deeper.
"""
import math

from mathutils import Matrix, Vector

import sheets
from kit import GLASS, WOOD, YOGURT, Kit, clamp, luck, rough, smooth  # noqa: F401

X, Z = 4.5, 3.5             # the middle of the walls
FLOOR = 0.28
SOIL = -0.26
DOOR, DOOR_TOP = 1.4, 3.68  # half of its width, and the height of the lintel. Bigfoot is 3 m tall
ROW = 0.41                  # from one log to the next
WINDOW = (1.0, 1.28, 2.62)  # half of its width, and where it starts and ends
PORCH = -5.6                # its front edge
SLOPE = math.radians(29)
RIDGE = 7.3
UP = Vector((0, 1, 0))
# Where Bigfoot walks: from the step to his couch, and from the door to the yogurt machine.
WALKS = [((0, -5.7), (0, -2.6)), ((0, -2.6), (-1.7, .3)), ((0, -2.6), (.55, 1.7))]


def roof(side, down, z):
    """A point under the boards of the roof. down is the distance from the ridge. The old roof sags between the walls."""
    sag = .24 * (1 - clamp(abs(z) / 4.4) ** 2) + .10 * math.sin(clamp(down / 6) * math.pi) + .03 * rough(z * .5, down * .4, side)
    return Vector((side * down * math.cos(SLOPE), RIDGE - down * math.sin(SLOPE) - sag, z))


def roof_height(x, z):
    return roof(1, abs(x) / math.cos(SLOPE), z).y


def porch_roof(x, down):
    """The same for the roof of the porch, which starts at the wall."""
    slope = math.radians(17)
    return Vector((x, 4.72 - down * math.sin(slope) - .05 * math.sin(x * .9 + 1) - .03 * abs(x) / 4, -3.45 - down * math.cos(slope)))


def out_of(side):
    return Vector((side * math.sin(SLOPE), math.cos(SLOPE), 0))


# ---------------------------------------------------------------- walls

def walls(kit):
    for number in range(11):
        y = .22 + number * ROW
        lean = lambda k: .035 * rough(number * 2.1, k * 3.7)  # noqa: E731
        reach = lambda k: .45 + .22 * luck(number, k, 2)  # noqa: E731
        size = lambda k: .222 + .026 * rough(number * 1.3, k * 7.1)  # noqa: E731
        # Behind there is a window for nobody, so these logs are whole.
        kit.log((-X - reach(1), y + lean(1), Z), (X + reach(2), y + lean(2), Z), size(1), size(2))
        if y < DOOR_TOP + .3:
            # His claws, next to the door.
            claws = number in (4, 5)
            row, start = (sheets.LOGS[2], sheets.CLAWS[number - 4] - 2.35 - reach(3) + (.16 if number == 5 else 0)) if claws else (None, None)
            kit.log((-X - reach(3), y + lean(3), -Z), (-DOOR - .16, y + lean(4), -Z), size(3), size(4), row, start, False if claws else None,
                    cut=(True, False), tone=1.04 if claws else None)
            kit.log((DOOR + .16, y + lean(5), -Z), (X + reach(4), y + lean(6), -Z), size(5), size(6), cut=(False, True))
        else:
            kit.log((-X - reach(3), y + lean(3), -Z), (X + reach(4), y + lean(6), -Z), size(3), size(6))
    # The lowest logs, half in the soil.
    for z in (-Z, Z):
        kit.log((-X - .5, .22 - ROW, z), (X + .55, .20 - ROW, z), .235, .23)
    for number in range(-2, 11):
        y = .22 + (number + .5) * ROW
        for side in (-1, 1):
            lean = lambda k: .035 * rough(number * 2.3 + 40, k * 3.1, side)  # noqa: E731
            reach = lambda k: .42 + .22 * luck(number + 30, k, side)  # noqa: E731
            size = lambda k: .222 + .026 * rough(number * 1.7 + 20, k * 6.1, side)  # noqa: E731
            x, half = side * X, WINDOW[0] + .1
            if WINDOW[1] - .16 < y < WINDOW[2] + .16:
                kit.log((x, y + lean(1), -Z - reach(1)), (x, y + lean(2), -half), size(1), size(2), cut=(True, False))
                kit.log((x, y + lean(3), half), (x, y + lean(4), Z + reach(2)), size(3), size(4), cut=(False, True))
            else:
                kit.log((x, y + lean(1), -Z - reach(1)), (x, y + lean(4), Z + reach(2)), size(1), size(4))
    # Clay fills the space between the logs.
    for z in (-Z, Z):
        for a, b, low, high in ((-X, -DOOR - .2, 0, 4.5), (DOOR + .2, X, 0, 4.5), (-DOOR - .3, DOOR + .3, 0 if z > 0 else 4.0, 4.5)):
            clay(kit, (a, low, z), (b, low, z), (b, high, z), (a, high, z))
        points = [(-X, 4.5, z), (X, 4.5, z)] + [(x, roof_height(x, z) - .02, z) for x in (X, 2.2, 0, -2.2, -X)]
        for a, b in zip(points[2:], points[3:]):
            clay(kit, (a[0], 4.5, z), (b[0], 4.5, z), b, a)
    for x in (-X, X):
        half, low, high = WINDOW[0] + .1, WINDOW[1] - .1, WINDOW[2] + .1
        for a, b, bottom, top in ((-Z, -half, 0, 4.6), (half, Z, 0, 4.6), (-half, half, 0, low), (-half, half, high, 4.6)):
            clay(kit, (x, bottom, a), (x, bottom, b), (x, top, b), (x, top, a))


def clay(kit, *corners):
    """Seen from both sides."""
    a, b = Vector(corners[0]), Vector(corners[1])
    out = (b - a).cross(UP).normalized()
    long = (b - a).length
    for sign in (-1, 1):
        kit.flat([Vector(c) + out * sign * .07 for c in corners], [sheets.CLAY.uv(0, .005), sheets.CLAY.uv(long, .005), sheets.CLAY.uv(long, .095), sheets.CLAY.uv(0, .095)],
                 WOOD, .72, out=out * sign)


def gables(kit):
    for z in (-Z, Z):
        for number in range(7):
            y = .22 + (11 + number) * ROW
            half = (RIDGE - .24 - y - .12) / math.tan(SLOPE) - .12
            if half > .3:
                kit.log((-half, y, z), (half, y + .03 * rough(number, z), z), .218, .205, cut=(False, False))


def door(kit):
    hewn = [sheets.PLANKS[0], sheets.PLANKS[2]]
    for side in (-1, 1):
        x = side * (DOOR + .17)
        points = [(x + .03 * rough(side * 3, y * .8), y, -Z - .03) for y in ([.1, .7, 1.3, 1.9, 2.5, 3.1, 3.75] if kit.fine else [.1, 3.75])]
        kit.board(points, (1, 0, 0), (0, 0, -1), .34, .58, hewn[side > 0], 0, uneven=.028, bevel=.03)

    # He hits his head here every morning.
    def bitten(p, t, side, top):
        if side > 0:
            hole = .17 * math.exp(-((p.x - .12) / .34) ** 2) + .045 * math.exp(-((p.x + .55) / .13) ** 2)
            jag = .035 * rough(p.x * 9, top) * smooth(.75, .2, abs(p.x - .05))
            p = p + Vector((0, hole * (1.0 if top > 0 else .72) + jag, .05 * top * smooth(.5, 0, abs(p.x - .12))))
        return p

    xs = [-2.15, -1.5, -.95, -.68, -.55, -.42, -.25, -.08, .08, .22, .38, .55, .85, 1.4, 2.1] if kit.fine else [-2.15, -.4, .12, .6, 2.1]
    kit.board([(x, DOOR_TOP + .22 + .02 * x, -Z - .06) for x in xs], (0, -1, 0), (0, 0, -1), .44, .62, sheets.PLANKS[1], 0, False, .012, .03,
              reshape=bitten, tone=1.02)

    # The door hangs open on its last hinge.
    swing = Matrix.Rotation(math.radians(-4.5), 3, "Z")
    hinge = Vector((DOOR + .36, .42, -Z - .40))
    for number in range(6):
        x = .22 + number * .44
        short = (.0, .06, .02, .16, .0, .09)[number]
        low, high = hinge + swing @ Vector((x, .02 + short, 0)), hinge + swing @ Vector((x, 3.1 - .04 * rough(number, 5), 0))
        kit.board([low, low.lerp(high, .5), high], swing @ Vector((1, 0, 0)), (0, 0, -1), .425, .09, uneven=.012, ends=(.02 * rough(number, 1), .03 * rough(number, 2)))
    for y, lean in ((.62, .03), (2.55, -.05)):
        a, b = hinge + swing @ Vector((.02, y, -.09)), hinge + swing @ Vector((2.6, y + lean, -.09))
        kit.board([a, b], (0, 1, 0), (0, 0, -1), .26, .08)
    a, b = hinge + swing @ Vector((.18, .84, -.085)), hinge + swing @ Vector((2.45, 2.36, -.085))
    kit.board([a, b], (-.55, .83, 0), (0, 0, -1), .22, .06)


def windows(kit):
    half, low, high = WINDOW
    for side in (-1, 1):
        x, out = side * X, Vector((side, 0, 0))
        tilt = .035 * side
        for y, more in ((low - .06, .22), (high + .07, .30)):
            kit.board([(x, y - tilt, -half - more), (x, y + .02 * side, 0), (x, y + tilt, half + more)], (0, 1, 0), out, .22, .56, uneven=.02, bevel=.025)
        for z in (-half - .06, half + .06):
            kit.board([(x, low, z), (x, (low + high) / 2, z + .02), (x, high, z - .015)], (0, 0, 1), out, .20, .54, uneven=.018, bevel=.025)
        if kit.fine:
            kit.board([(x, low, .05), (x, high, -.04)], (0, 0, 1), out, .085, .10, sheets.PLANKS[2], uneven=.008, bevel=.01)
            kit.board([(x, 2.0, -half), (x, 1.93, half)], (0, 1, 0), out, .085, .085, sheets.PLANKS[2], uneven=.008, bevel=.01)
        # Three panes: somebody threw a cup through the last one.
        for number, (z0, z1, y0, y1) in enumerate(((-half, 0, low, 1.95), (0, half, low, 1.95), (-half, 0, 1.95, high), (0, half, 1.95, high))):
            if number == (3 if side < 0 else 0):
                continue
            for face in (-1, 1):
                kit.flat([(x, y0, z0), (x, y0, z1), (x, y1, z1), (x, y1, z0)], [(0, 0), (1, 0), (1, 1), (0, 1)], GLASS, out=out * face)
        # Shutters. The chimney is in the place of one of them.
        for way in (-1, 1):
            if side > 0 and way > 0:
                continue
            drop = Matrix.Rotation(math.radians(9 if side < 0 and way < 0 else 2 * way), 3, "X")
            corner = Vector((x + side * .30, low - .04, way * (half + .18)))
            for number in range(3):
                z = way * (.17 + number * .33)
                a, b = corner + drop @ Vector((0, .03 * rough(number, way, side), z)), corner + drop @ Vector((0, 1.42 + .04 * rough(number, side), z))
                kit.board([a, b], (0, 0, 1), out, .315, .07, uneven=.012)
            for y in (.26, 1.12):
                a, b = corner + drop @ Vector((side * .06, y, way * .03)), corner + drop @ Vector((side * .06, y + .03, way * .98))
                kit.board([a, b], (0, 1, 0), out, .15, .05)


# ---------------------------------------------------------------- floor and porch

def floors(kit):
    step = .45 if kit.fine else 7
    wide = 9.0 / 15
    for number in range(15):
        x = -X + .15 + (number + .5) * (wide - .02)
        count = round(7.0 / step)
        y = FLOOR - .05 + .012 * rough(number * 2.7)
        kit.board([(x, y + .008 * rough(number, i * .7), -3.45 + 6.9 * i / count) for i in range(count + 1)], (1, 0, 0), UP, wide - .035, .10, uneven=.010,
                  under=False)
    # What shows between the boards.
    kit.flat([(-X, FLOOR - .085, -Z), (X, FLOOR - .085, -Z), (X, FLOOR - .085, Z), (-X, FLOOR - .085, Z)], [sheets.CLAY.uv(0, .02)] * 4, WOOD, .25, out=UP)

    kit.board([(x, FLOOR + .012 + .01 * rough(x * 2, 5), -Z - .02) for x in (-1.45, -.7, 0, .7, 1.45)], (0, 0, 1), UP, .42, .07, sheets.PLANKS[2], uneven=.018)

    long = 5.15
    for number in range(4):
        z = PORCH + .24 + number * .47
        count = round(2 * long / step)
        ends = [long + .16 * rough(number, 1), long + .16 * rough(number, 2)]
        y = FLOOR - .06 + .010 * rough(number * 3.7)
        kit.board([(-ends[0] + (ends[0] + ends[1]) * i / count, y + .012 * rough(number + 9, i * .6), z) for i in range(count + 1)], (0, 0, 1), UP, .44, .12,
                  uneven=.014, under=False, ends=(.03 * rough(number, 3), .03 * rough(number, 4)))
    kit.flat([(-5, FLOOR - .14, PORCH + .05), (5, FLOOR - .14, PORCH + .05), (5, FLOOR - .14, -Z), (-5, FLOOR - .14, -Z)], [sheets.CLAY.uv(0, .02)] * 4,
             WOOD, .25, out=UP)
    for number, x in enumerate((-4.6, -2.5, -.2, 2.3, 4.55)):
        kit.log((x, .06, PORCH - .16 - .10 * luck(number, 8)), (x + .05, .05, -3.6), .125, bend=.02, cut=(True, False))
    # The step: half a log, hollow in the middle.
    kit.board([(x, .10 - .02 * math.exp(-(x / .7) ** 2) + .01 * rough(x), PORCH - .34 + .03 * x) for x in ([-1.75, -1, -.4, .2, .8, 1.7] if kit.fine else [-1.75, 1.7])],
              (0, 0, 1), UP, .52, .19, sheets.PLANKS[1], uneven=.03, bevel=.035, under=False)
    for number, (x, z) in enumerate(((-4.75, -3.75), (4.7, -3.7), (-4.7, 3.75), (4.75, 3.7), (-4.55, -5.3), (4.6, -5.25), (-1.95, -5.35), (1.9, -5.3))):
        kit.stone((x, -.08, z), (.72 + .16 * luck(number, 1), .56, .66), 200 + number, hide=((0, -1, 0),), turn=rough(number, 4))
    # A lower step, on the path, and what is behind and under both of them.
    kit.board([(x, SOIL + .15 - .015 * math.exp(-(x / .7) ** 2) + .01 * rough(x, 7), PORCH - .80 - .04 * x) for x in ([-1.4, -.7, 0, .75, 1.45] if kit.fine else [-1.4, 1.45])],
              (0, 0, 1), UP, .50, .19, sheets.PLANKS[0], uneven=.03, bevel=.035, under=False)
    kit.board([(x, -.07, PORCH + .06) for x in (-2.3, 0, 2.3)], (0, 1, 0), (0, 0, -1), .42, .08, sheets.PLANKS[1], under=False, tone=.8)
    for number, x in enumerate((-1.25, .1, 1.3)):
        kit.stone((x, -.12, PORCH - .36), (.42, .30, .40), 230 + number, hide=((0, -1, 0),), turn=rough(number, 6))


def porch(kit):
    posts = ((-4.35, .17), (-2.0, .15), (2.05, .16), (4.4, .165))
    for number, (x, r) in enumerate(posts):
        kit.log((x + .10 * rough(number, 5), .1, -5.32), (x, 3.92, -5.30 + .05 * rough(number, 6)), r * 1.18, r * .92, seam=Vector((0, 0, 1)), bend=.10, cut=(False, False),
                step=.55)
        # A crooked arm between the post and the beam, on the side away from the door.
        way = 1 if x < 0 else -1
        way = way if abs(x) > 3 else -way
        kit.log((x, 3.05, -5.30), (x + way * .62, 3.80, -5.28), .075, .07, seam=UP, bend=.03, cut=(False, False), step=.4)
    kit.log((-5.25, 3.90, -5.30), (5.2, 3.93, -5.30), .165, .15, bend=.05)
    for a, b in ((-4.35, -2.0), (4.4, 2.05)):
        for y, r in ((1.18, .065), (.78, .055)):
            way = math.copysign(1, b - a)
            kit.log((a - .22 * way, y + .07 * rough(a, y), -5.36), (b + .16 * way, y + .06 * rough(b, y), -5.36), r, r * .85, bend=.05, step=.5)
    for number in range(9):
        x = -4.7 + number * 1.175
        kit.log(porch_roof(x, -.1) - UP * .10, porch_roof(x, 2.45) - UP * .11, .075, .07, bend=.02, cut=(False, True))
    boards(kit, 25, -5.0, .405, 2.6, lambda place, down: porch_roof(place, down), (1, 0, 0), Vector((0, math.cos(.297), -math.sin(.297))), 300)


# ---------------------------------------------------------------- roof and chimney

def boards(kit, count, first, pitch, long, place, across, out, seed, broken=()):
    """Boards that lie next to each other, every other one on top of its neighbors."""
    for number in range(count):
        key = seed + number
        over = number % 2
        reach = long + .20 * rough(key, 1) + (.06 if over else 0)
        if number in broken:
            reach *= .68
        at = first + (number + .5) * pitch + .02 * rough(key, 2)
        turn = .035 * rough(key, 3)
        steps = max(round(reach / 1.15), 2) if kit.fine else 1
        points = []
        for i in range(steps + 1):
            down = reach * i / steps
            lift = .035 + .055 * over + .012 * rough(key, 4) + .030 * (down / long) ** 2 * (1 + rough(key, 5))
            points.append(place(at + turn * (down / long - .5) * 2, down) + out * lift)
        kit.board(points, across, out, .555 + .035 * rough(key, 6), .065, uneven=.022, bevel=.014, ends=(0, .05 * rough(key, 7) + (.16 if number in broken else 0)))


def roofs(kit):
    for side in (-1, 1):
        boards(kit, 23, -4.65, .405, 6.05, lambda z, down, side=side: roof(side, down, z), (0, 0, 1), out_of(side), 100 + 50 * side, (6,) if side < 0 else (15,))
        for down in (2.0, 4.1):
            a, b = roof(side, down, -4.55) - out_of(side) * .13, roof(side, down, 4.55) - out_of(side) * .13
            middle = roof(side, down, 0) - out_of(side) * .13
            kit.log(a, middle, .125, .12, bend=.03, cut=(True, False))
            kit.log(middle, b, .12, .125, bend=.03, cut=(False, True))
        # A repair, nailed across the broken board.
        z = -4.65 + (6.5 if side < 0 else 15.5) * .405
        points = [roof(side, 4.55 + .25 * i, z - .75 + .75 * i) + out_of(side) * .185 for i in range(3)]
        kit.board(points, points[0] - points[0].lerp(roof(side, 6, z), .5), out_of(side), .34, .06, sheets.PLANKS[2], uneven=.02)
    # The ridge: a log under the boards and another over them, both bent like the roof.
    for low, r in ((-.17, .16), (.17, .19)):
        points = [roof(1, 0, z) + UP * low for z in (-4.95, -2.4, 0, 2.4, 4.9)]
        for i, (a, b) in enumerate(zip(points, points[1:])):
            kit.log(a, b, r, r, bend=.02, cut=(i == 0, i == 3), start=2.5 * i, back=False, row=sheets.LOGS[low > 0], tone=1.0)
    for z in (-1.25, 1.3):
        kit.log((-X + .1, 4.44, z), (X - .1, 4.46, z), .16, .15, bend=.05, cut=(False, False))


def mosses(kit):
    places = [(-1, 4.9, -3.2, .75, .55), (-1, 2.2, -1.2, .60, .42), (-1, 5.3, .6, .55, .70), (-1, 3.4, 2.6, .8, .6), (-1, .7, 3.0, .5, .55),
              (1, 5.1, -2.6, .62, .72), (1, 1.6, -3.4, .5, .42), (1, 3.3, -.4, .72, .55), (1, 4.7, 3.9, .7, .42), (1, .9, 1.4, .45, .6)]
    for number, (side, down, z, a, b) in enumerate(places):
        def surface(p, q, side=side, down=down, z=z):
            return roof(side, clamp(down + p, .15, 6.0), z + q) + out_of(side) * .135, out_of(side)
        kit.moss(surface, (a, b), 11 + number * 3, .06)
    for number, (x, down, a, b) in enumerate(((-3.6, 1.7, .60, .45), (3.1, .5, .75, .36), (.9, 2.1, .42, .30))):
        def flat(p, q, x=x, down=down):
            return porch_roof(x + p, clamp(down + q, .1, 2.6)) + UP * .14, Vector((0, .956, -.292))
        kit.moss(flat, (a, b), 71 + number * 3, .07)
    # On the damp logs near the ground, where the sun never gets.
    for number, (x, y, a, b) in enumerate(((-3.2, .42, .55, .17), (1.6, .40, .8, .15))):
        def behind(p, q, x=x, y=y):
            return Vector((x + p, y + q, Z + .19)), Vector((0, .25, .97))
        kit.moss(behind, (a, b), 91 + number * 3, .05)


CHIMNEY = (X + .74, 2.25)


def chimney(kit):
    x, z = CHIMNEY
    top, y, course = 8.05, SOIL - .1, 0

    def size(at):
        slim = smooth(2.3, 3.5, at)
        return 1.18 - .22 * slim, 1.62 - .52 * slim

    if not kit.fine:
        for a, b in ((0, 2.7), (2.7, 5.4), (5.4, top)):
            wide = size((a + b) / 2)
            kit.stone((x, (a + b) / 2, z), (wide[0], b - a + .1, wide[1]), course, .06)
            course += 1
        return
    # Dark clay inside, for the gaps between the stones.
    for low, high in ((0, 2.5), (2.5, top - .12)):
        wide, deep = size(high)
        for out, across in (((1, 0, 0), (0, 0, 1)), ((-1, 0, 0), (0, 0, 1)), ((0, 0, 1), (1, 0, 0)), ((0, 0, -1), (1, 0, 0)), ((0, 1, 0), (1, 0, 0))):
            out, across = Vector(out), Vector(across)
            half = Vector((wide / 2 - .11, (high - low) / 2, deep / 2 - .11))
            up = out.cross(across)
            middle = Vector((x, (low + high) / 2, z)) + Vector([o * h for o, h in zip(out, half)])
            a, b = (Vector([d * h for d, h in zip(one, half)]) for one in (across, up))
            kit.flat([middle - a - b, middle + a - b, middle + a + b, middle - a + b], [sheets.CLAY.uv(p, q) for p, q in ((0, .01), (1, .01), (1, .09), (0, .09))],
                     WOOD, .45, out=out)
    while y < top - .15:
        high = .27 + .22 * luck(course, 1)
        last = y + high >= top - .15
        wide, deep = size(y + high / 2)
        if last:
            wide, deep, high = wide + .22, deep + .22, .24
        lean = Vector((.07 * rough(y * .4, 1) - .012 * y, 0, .08 * rough(y * .4, 2)))
        # The same number of stones on each side, but the joints never line up.
        count = 3 if deep > 1.35 else 2
        shift = (.14 + .16 * luck(course, 3)) * (1 if course % 2 else -1)
        cuts = [0, *[(i + shift + .16 * rough(course, i * 3)) / count for i in range(1, count)], 1]
        split = .5 + shift * .7
        for a, b in zip(cuts, cuts[1:]):
            for c, d in ((0, split), (split, 1)):
                middle = Vector((x + ((c + d) / 2 - .5) * wide, y + high / 2, z + ((a + b) / 2 - .5) * deep)) + lean
                key = course * 11 + int(a * 40) + int(c * 7)
                puff = .10 + .09 * luck(key, 7)
                middle += Vector((.035 * rough(key, 8), .02 * rough(key, 10), .035 * rough(key, 9)))
                hide = [(0, 0, 1)] if b < 1 else []
                hide += [(0, 0, -1)] if a > 0 else []
                hide += [(1, 0, 0)] if d < 1 else [(-1, 0, 0)]
                if last or course == 0:
                    hide = []
                kit.stone(middle, ((d - c) * wide + puff, high + .05 + .07 * luck(key, 12), (b - a) * deep + puff), key, .13, hide, .09 * rough(key, 11))
        y += high
        course += 1


def spills(kit):
    """Yogurt, on the floor near the machine and on the doorstep."""
    top = FLOOR + .012
    kit.drop((-.55, top, 1.75), (.24, .17), 4, .035)
    kit.drop((-.20, top, 1.42), (.07, .06), 9, .02)
    kit.drop((.95, top, -4.15), (.15, .11), 15, .026)


# ---------------------------------------------------------------- the whole cabin

def wear(p, n):
    """1 where Bigfoot rubs the wood smooth and light."""
    worn = 0.0
    if n.y > .7 and abs(p.y - FLOOR) < .08 or (p.z < PORCH and n.y > .5 and p.y < .3):
        near = 9.0
        for (ax, az), (bx, bz) in WALKS:
            way, to = Vector((bx - ax, bz - az)), Vector((p.x - ax, p.z - az))
            near = min(near, (to - way * clamp(to.dot(way) / way.length_squared)).length)
        worn = max(worn, 1 - smooth(.25, .95, near + .16 * rough(p.x * 1.4, p.z * 1.4)))
    if -4.0 < p.z < -3.1:
        # The lintel, and the sides of the door at the height of his shoulders and hands.
        if DOOR_TOP - .1 < p.y < DOOR_TOP + .3:
            worn = max(worn, 1.0 * math.exp(-((p.x - .1) / .5) ** 2) * smooth(DOOR_TOP + .30, DOOR_TOP + .12, p.y))
        if abs(abs(p.x) - DOOR - .1) < .16:
            worn = max(worn, .8 * math.exp(-((p.y - 1.9) / .8) ** 2))
    return worn


def make(fine=True):
    kit = Kit(fine)
    for build in (walls, gables, door, windows, floors, porch, roofs, mosses, chimney):
        before = kit.triangles()
        build(kit)
        print("   ", build.__name__, kit.triangles() - before)
    if fine:
        spills(kit)
    return kit
