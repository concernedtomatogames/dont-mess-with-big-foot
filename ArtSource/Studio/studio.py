"""The cabin where the photographers meet: one room of crooked logs with a big cork board, where the game hangs the best photos of the
group. Coordinates are Unity's, in meters, with the floor at 0. The camera of the menu stands at VIEW and looks at +z."""
import math
import os
import sys

from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Outfits"), os.path.join(HERE, "..", "Things"), os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import outfits  # noqa: E402
import sheets  # noqa: E402
from kit import GLASS, WOOD, Kit, clamp, luck, rough  # noqa: E402
from things import AHEAD, RIGHT, UP, around, sheet  # noqa: E402

ROOM = "Autumn_Studio"
VIEW, ANGLE = Vector((0, 1.35, -.5)), 50
LEFT, RIGHT_, FRONT, BACK, HIGH = -2.6, 2.9, -2.6, 2.1, 2.72     # the faces of the walls, inside
LOG, ROW = .165, .29
WINDOW = (-1.90, -.66, .98, 1.98)       # in the back wall: x0, x1, y0, y1
BOARD = (.93, 1.47, 2.42, 1.80)         # the cork: its middle and its size. StudioRoom.cs hangs the photos there
BENCH = (-.34, 2.72, 1.52, .64)         # x0, x1, its front and its height


def walls(kit):
    x0, x1, y0, y1 = WINDOW
    for number in range(10):
        y = .12 + number * ROW
        size = lambda k: LOG + .018 * rough(number * 1.3, k * 7.1)  # noqa: E731
        lean = lambda k: .022 * rough(number * 2.1, k * 3.7)  # noqa: E731
        z = BACK + LOG - .02
        if y0 - .08 < y < y1 + .08:
            kit.log((LEFT - .3, y + lean(1), z), (x0 - .04, y + lean(2), z), size(1), size(2), cut=(False, False), seam=AHEAD, step=1.3)
            kit.log((x1 + .04, y + lean(3), z), (RIGHT_ + .3, y + lean(4), z), size(3), size(4), cut=(False, False), seam=AHEAD, step=1.3)
        else:
            kit.log((LEFT - .3, y + lean(1), z), (RIGHT_ + .3, y + lean(4), z), size(1), size(4), cut=(False, False), seam=AHEAD, step=1.3)
        kit.log((LEFT - .3, y + lean(9), FRONT - LOG), (RIGHT_ + .3, y + lean(8), FRONT - LOG), size(5), size(6), cut=(False, False), seam=-AHEAD, step=2)
        for side, x in ((-1, LEFT - LOG + .02), (1, RIGHT_ + LOG - .02)):
            kit.log((x, y - ROW / 2 + lean(5 + side), FRONT - .2), (x, y - ROW / 2 + lean(7 + side), BACK + .2), size(7 + side), size(10 + side), cut=(False, False),
                    seam=RIGHT * side, step=1.3)
    # Clay between them, and darkness behind.
    for a, b, out in (((LEFT, BACK + .17), (x0 - .1, BACK + .17), -AHEAD), ((x1 + .1, BACK + .17), (RIGHT_, BACK + .17), -AHEAD), ((LEFT, FRONT - .17), (RIGHT_, FRONT - .17), AHEAD),
                      ((LEFT - .15, FRONT), (LEFT - .15, BACK), RIGHT), ((RIGHT_ + .15, FRONT), (RIGHT_ + .15, BACK), -RIGHT)):
        kit.flat([(a[0], 0, a[1]), (b[0], 0, b[1]), (b[0], HIGH + .1, b[1]), (a[0], HIGH + .1, a[1])],
                 [sheets.CLAY.uv(0, .005), sheets.CLAY.uv(5, .005), sheets.CLAY.uv(5, .095), sheets.CLAY.uv(0, .095)], WOOD, .62, out=out)
    for low, high in ((0, y0), (y1, HIGH + .1)):
        kit.flat([(x0 - .1, low, BACK + .17), (x1 + .1, low, BACK + .17), (x1 + .1, high, BACK + .17), (x0 - .1, high, BACK + .17)],
                 [sheets.CLAY.uv(0, .005), sheets.CLAY.uv(1, .005), sheets.CLAY.uv(1, .095), sheets.CLAY.uv(0, .095)], WOOD, .62, out=-AHEAD)


def floor_and_roof(kit):
    count = 13
    wide = (RIGHT_ - LEFT + .4) / count
    for number in range(count):
        x = LEFT - .2 + (number + .5) * wide
        kit.board([(x, -.05 + .006 * rough(number, k), FRONT - .3 + (BACK - FRONT + .6) * k / 3) for k in range(4)], RIGHT, UP, wide - .022, .09, uneven=.006, bevel=.009, under=False)
    kit.flat([(LEFT - .2, -.08, FRONT - .2), (RIGHT_ + .2, -.08, FRONT - .2), (RIGHT_ + .2, -.08, BACK + .2), (LEFT - .2, -.08, BACK + .2)], [sheets.CLAY.uv(0, .02)] * 4, WOOD, .25, out=UP)
    for number in range(9):
        z = FRONT + (number + .5) * (BACK - FRONT) / 9
        kit.board([(LEFT - .2, HIGH + .05, z), (RIGHT_ + .2, HIGH + .05, z)], AHEAD, -UP, .50, .06, uneven=.01, under=False, tone=.8)
    kit.flat([(LEFT - .3, HIGH + .12, FRONT - .3), (RIGHT_ + .3, HIGH + .12, FRONT - .3), (RIGHT_ + .3, HIGH + .12, BACK + .3), (LEFT - .3, HIGH + .12, BACK + .3)], [sheets.CLAY.uv(0, .02)] * 4,
             WOOD, .2, out=-UP)
    for z in (-1.7, -.1, 1.45):
        kit.log((LEFT - .1, HIGH - .06, z), (RIGHT_ + .1, HIGH - .03, z), .115, .125, cut=(False, False), seam=UP, step=1.3)


def window(kit):
    x0, x1, y0, y1 = WINDOW
    z, half = BACK + .10, (x1 - x0) / 2
    middle = (x0 + x1) / 2
    kit.board([(x0 - .16, y0 - .05, BACK + .02), (middle, y0 - .035, BACK + .01), (x1 + .17, y0 - .045, BACK + .02)], AHEAD, UP, .42, .075, sheets.PLANKS[2], uneven=.01)
    kit.board([(x0 - .18, y1 + .07, z), (x1 + .18, y1 + .09, z)], UP, -AHEAD, .17, .28, uneven=.012)
    for x in (x0 - .03, x1 + .03):
        kit.board([(x, y0 - .02, z), (x + .01, y1 + .02, z)], RIGHT, -AHEAD, .13, .28, uneven=.010)
    kit.board([(middle, y0, z + .03), (middle + .01, y1, z + .03)], RIGHT, -AHEAD, .055, .06, sheets.PLANKS[2], uneven=.005, bevel=.008)
    kit.board([(x0, 1.50, z + .03), (x1, 1.485, z + .03)], UP, -AHEAD, .055, .055, sheets.PLANKS[2], uneven=.005, bevel=.008)
    for a, b in ((x0, middle), (middle, x1)):
        for low, high in ((y0, 1.49), (1.49, y1)):
            for face in (-1, 1):
                kit.flat([(a, low, z + .03), (b, low, z + .03), (b, high, z + .03), (a, high, z + .03)], [(0, 0), (1, 0), (1, 1), (0, 1)], GLASS, out=AHEAD * face)
    # Curtains on a branch.
    kit.log((x0 - .30, y1 + .19, BACK - .07), (x1 + .28, y1 + .21, BACK - .07), .020, .016, bend=.015, step=.6, sides=5)
    for side, x in ((-1, x0 - .04), (1, x1 + .06)):
        rows = []
        for y, wide, more in ((y1 + .20, .15, .0), (1.52, .105, .01), (1.32, .085, .015), (.80, .14, .0)):
            rows.append([Vector((x + wide * t * 1.0, y, BACK - .075 - more + .028 * math.cos(t * 9.4 + side))) for t in (k / 4 - 1 for k in range(9))])
        sheet(kit, rows, ("curtain", 0, 1, 1, 0), -AHEAD, material=ROOM)
        kit.tube([(x - .10, 1.325, BACK - .135), (x, 1.315, BACK - .150), (x + .10, 1.325, BACK - .135)], .013, ("petal", 0, 1, 0, 1), sides=5)
    # The photos that dry over it.
    points = [Vector((x0 - .42 + (x1 - x0 + .80) * t, y1 + .46 - .09 * math.sin(math.pi * t), BACK - .05)) for t in (k / 8 for k in range(9))]
    kit.tube(points, .004, ("pages", 0, 1, 0, 1), ROOM, sides=3, tone=.6)
    for k, t in enumerate((.12, .31, .50, .70, .88)):
        at = Vector((x0 - .42 + (x1 - x0 + .80) * t, y1 + .46 - .09 * math.sin(math.pi * t) + .008, BACK - .058))
        u, v = (k % 2) / 2, (k // 2 % 2) / 2
        picture(kit, at - UP * .088, .145, .172, "print", (u, u + .5, v, v + .5), .05 * rough(k, 2), lean=.02)
        kit.board([at - UP * .022 - AHEAD * .006, at + UP * .016 - AHEAD * .006], RIGHT, -AHEAD, .011, .012, sheets.PLANKS[2], uneven=0, bevel=.002)


def picture(kit, at, wide, high, patch, part=(0, 1, 0, 1), turn=0.0, lean=0.0, out=-AHEAD, bent=.008):
    """Paper on a wall, a little bent. Whoever looks at it has the left where it should be."""
    at = Vector(at)
    across = UP.cross(out) * -1
    across = across * math.cos(turn) + UP * math.sin(turn)
    up = out.cross(across)
    up = up if up.y > 0 else -up
    rows = []
    for b in (-1, 1):
        rows.append([at + across * a * wide / 2 + up * b * high / 2 + out * (bent * a * a + lean * (1 - b) / 2) for a in (-1, 0, 1)])
    viewer = across.dot(UP.cross(out)) < 0
    u0, u1, v0, v1 = part
    sheet(kit, rows, (patch, u0 if viewer else u1, u1 if viewer else u0, v0, v1), out, material=ROOM)


def board(kit):
    x, y, wide, high = BOARD
    z = BACK - .075
    rows = [[Vector((x + wide * (a - .5), y + high * (b - .5), z)) for a in (0, .25, .5, .75, 1)] for b in (0, .34, .67, 1)]
    sheet(kit, rows, ("cork", 0, 1, 0, 1), -AHEAD, material=ROOM)
    for side in (-1, 1):
        kit.board([(x + side * (wide / 2 + .03), y - high / 2 - .09, z), (x + side * (wide / 2 + .035), y + high / 2 + .08, z)], RIGHT, -AHEAD, .10, .09, sheets.PLANKS[2], uneven=.008)
        kit.board([(x - wide / 2 - .12, y + side * (high / 2 + .03) - .006, z - .008), (x + wide / 2 + .12, y + side * (high / 2 + .03) + .008, z - .008)], UP, -AHEAD, .10, .09,
                  sheets.PLANKS[0], uneven=.008)
    # Light bulbs on a wire, from nail to nail.
    nails = [x - wide / 2 - .52, x - wide / 4 - .22, x + .06, x + wide / 4 + .24, x + wide / 2 + .42]
    for k, (a, b) in enumerate(zip(nails, nails[1:])):
        high_ = y + high / 2 + .185
        points = [Vector((a + (b - a) * t, high_ - .085 * math.sin(math.pi * t), BACK - .10)) for t in (0, .2, .4, .6, .8, 1)]
        kit.tube(points, .006, ("leather", 0, 1, 0, .2), sides=4, tone=.6)
        for t in (.2, .5, .8):
            p = Vector((a + (b - a) * t, high_ - .085 * math.sin(math.pi * t), BACK - .10))
            kit.lathe([(.012, -.030), (.010, 0)], p, UP, 6, ("leather", 0, 1, 0, .3), tone=.6)
            kit.lathe([(.0, -.084), (.022, -.070), (.024, -.050), (.012, -.028)], p, UP, 8, ("bulb", .35, .65, .35, .65), tone=1.35)


def book(kit, at, turn, size, patch, tilt=0.0):
    """An album that lies on something. size is wide, high and thick."""
    start = len(kit.part.points)
    a, b, h = size[0] / 2, size[1] / 2, size[2]
    for y, out in ((h, UP), (0, -UP)):
        kit.flat([(-a, y, -b), (a, y, -b), (a, y, b), (-a, y, b)], [sheets.patch_uv(patch, u, v) for u, v in ((0, 0), (1, 0), (1, 1), (0, 1))], ROOM, 1, out=out)
    for side in (-1, 1):
        ring = [(-a, 0, side * (b - .006)), (a, 0, side * (b - .006)), (a, h, side * (b - .006)), (-a, h, side * (b - .006))]
        kit.flat(ring, [sheets.patch_uv("pages", u, v) for u, v in ((0, 0), (1, 0), (1, .2), (0, .2))], ROOM, .95, out=AHEAD * side)
        for y in (.004, h - .004):
            kit.flat([(-a, y - .004, side * b), (a, y - .004, side * b), (a, y + .004, side * b), (-a, y + .004, side * b)], [sheets.patch_uv(patch, u, .95) for u in (.2, .8, .8, .2)], ROOM, 1, out=AHEAD * side)
    kit.flat([(a - .006, 0, -b), (a - .006, 0, b), (a - .006, h, b), (a - .006, h, -b)], [sheets.patch_uv("pages", u, v) for u, v in ((0, 0), (1, 0), (1, .2), (0, .2))], ROOM, .95, out=RIGHT)
    kit.flat([(-a, 0, -b), (-a, 0, b), (-a, h, b), (-a, h, -b)], [sheets.patch_uv(patch, u, v) for u, v in ((.02, 0), (.02, 1), (.12, 1), (.12, 0))], ROOM, 1, out=-RIGHT)
    outfits.move(kit, start, at, Matrix.Rotation(turn, 3, "Y") @ Matrix.Rotation(tilt, 3, "Z"))


def box(kit, at, turn, size):
    """A small box of film."""
    start = len(kit.part.points)
    a, h, b = (s / 2 for s in size)
    for out, ring in ((-AHEAD, ((-a, -h, -b), (a, -h, -b), (a, h, -b), (-a, h, -b))), (AHEAD, ((a, -h, b), (-a, -h, b), (-a, h, b), (a, h, b))),
                      (RIGHT, ((a, -h, -b), (a, -h, b), (a, h, b), (a, h, -b))), (-RIGHT, ((-a, -h, b), (-a, -h, -b), (-a, h, -b), (-a, h, b))),
                      (UP, ((-a, h, -b), (a, h, -b), (a, h, b), (-a, h, b)))):
        kit.flat(ring, [sheets.patch_uv("film", u, v) for u, v in ((0, 0), (1, 0), (1, 1), (0, 1))], ROOM, 1.05, out=out)
    outfits.move(kit, start, Vector(at) + UP * h, Matrix.Rotation(turn, 3, "Y"))


def bench(kit):
    """A long table under the photos, with everything for the next trip."""
    x0, x1, front, high = BENCH
    for k, (z, tone) in enumerate(((front + .11, 1.06), (front + .33, .96), (front + .53, 1.0))):
        kit.board([(x0 - .03 * luck(k), high - .035 + .004 * rough(k, 1), z), ((x0 + x1) / 2, high - .035, z), (x1, high - .035, z)], AHEAD, UP, .215, .07, uneven=.008, tone=tone)
    kit.board([(x0 + .05, high - .13, front + .05), (x1, high - .13, front + .05)], UP, -AHEAD, .11, .04, uneven=.008)
    kit.board([(x0 + .08, .20, front + .32), (x1, .20, front + .32)], AHEAD, UP, .50, .05, uneven=.008)
    for x in (x0 + .12, 1.15, x1 - .1):
        for z in (front + .09, front + .50):
            kit.log((x, 0, z), (x + .01, high - .07, z), .052, .048, bend=.012, step=.5, sides=7, cut=(False, False), seam=AHEAD)
    top = high + .002
    book(kit, (-.06, top, front + .28), .18, (.27, .30, .050), "album")
    book(kit, (-.05, top + .051, front + .29), -.10, (.25, .28, .042), "albumRed")
    book(kit, (-.07, top + .094, front + .27), .38, (.22, .25, .036), "album")
    for k, (x, z, turn) in enumerate(((.36, .20, .3), (.47, .24, -.2), (.41, .36, .9))):
        box(kit, (x, top, front + z), turn, (.085, .062, .085))
    box(kit, (.42, top + .063, front + .23), .55, (.085, .062, .085))
    # A cup of Bigfoot's yogurt, washed, is good for pencils.
    at = Vector((.66, top, front + .30))
    kit.lathe([(.036, .0), (.047, .092), (.050, .096), (.046, .094), (.036, .01)], at, UP, 12, ("bezel", 0, 1, .2, .8))
    for k, (patch, x, z) in enumerate((("petal", .03, .01), ("tomato", -.025, .02), ("leaf", .005, -.03), ("carrot", -.01, .035))):
        way = Vector((x * 1.4, .17 + .02 * luck(k), z * 1.4))
        kit.tube([at + Vector((-x * .6, .012, -z * .6)), at + way], .0050, (patch, .3, .6, .3, .6), sides=5)
        kit.lathe([(.0050, 0), (.0, .016)], at + way, way + Vector((x, .012, z)) * .6, 5, ("flour", 0, 1, 0, 1))
    # Photos without a place yet.
    for k, (x, z, turn) in enumerate(((.95, .19, .25), (1.03, .24, -.35), (1.00, .33, .1), (1.19, .20, -.1))):
        start = len(kit.part.points)
        u, v = (k % 2) / 2, (k // 2) / 2
        kit.flat([(-.058, 0, -.07), (.058, 0, -.07), (.058, 0, .07), (-.058, 0, .07)], [sheets.patch_uv("print", u + a * .5, v + b * .5) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))], ROOM, 1.1, out=UP)
        outfits.move(kit, start, (x, top + .003 + .002 * k, front + z), Matrix.Rotation(turn, 3, "Y"))
    # The loupe to look for feet.
    ring = [Vector((1.40 + .045 * c, top + .012, front + .24 + .045 * s)) for c, s in (around(k, 12) for k in range(13))]
    kit.tube(ring, .007, ("metal", 0, 1, 0, 1), sides=5)
    kit.tube([(1.44, top + .012, front + .215), (1.53, top + .012, front + .165)], [.007, .012], ("leather", 0, 1, .2, .8), sides=6)
    # Below, boxes for the winter.
    for k, x in enumerate((.25, .75, 1.55, 2.1)):
        wide, tall = .36 + .06 * luck(k), .20 + .05 * luck(k, 2)
        start = len(kit.part.points)
        a, b = wide / 2, .17
        for out, ring in ((-AHEAD, ((-a, 0, -b), (a, 0, -b), (a, tall, -b), (-a, tall, -b))), (RIGHT, ((a, 0, -b), (a, 0, b), (a, tall, b), (a, tall, -b))),
                          (-RIGHT, ((-a, 0, b), (-a, 0, -b), (-a, tall, -b), (-a, tall, b))), (UP, ((-a, tall, -b), (a, tall, -b), (a, tall, b), (-a, tall, b)))):
            kit.flat(ring, [sheets.patch_uv("cardboard", u, v) for u, v in ((.1, .1), (.6, .1), (.6, .7), (.1, .7))], "Autumn_Things", .95, out=out)
        outfits.move(kit, start, (x, .226, front + .30), Matrix.Rotation(.12 * rough(k, 5), 3, "Y"))


def hang(kit, hat, at, turn):
    start = len(kit.part.points)
    hat(kit)
    outfits.move(kit, start, at, turn)


def left_side(kit):
    """A rail with clothes, the map of the forest and a small table with albums."""
    x = LEFT + .03
    picture(kit, (x + .03, 1.62, .15), 1.25, 1.25, "map", out=RIGHT, turn=.02)
    for z, y in ((-.44, 2.21), (.74, 2.20), (-.45, 1.03), (.75, 1.06)):
        kit.pillow((x + .05, y, z), (.014, .014, .014), ("tomato", 0, 1, 0, 1), 2, across=6, rows=4)
    # Two trunks and a branch hold the clothes.
    for z in (.98, 1.92):
        kit.log((LEFT + .36, 0, z), (LEFT + .34, 1.78, z), .034, .026, bend=.02, step=.8, sides=6, seam=AHEAD)
    kit.log((LEFT + .36, 1.70, .84), (LEFT + .34, 1.72, 2.05), .026, .022, bend=.015, step=.6, sides=6)
    hang(kit, outfits.straw_hat, (LEFT + .36, 1.80, 1.00), Matrix.Rotation(.25, 3, "X") @ Matrix.Rotation(1.2, 3, "Y"))
    hang(kit, outfits.felt_hat, (LEFT + .35, 1.80, 1.88), Matrix.Rotation(-.2, 3, "X") @ Matrix.Rotation(1.9, 3, "Y"))
    for k, (z, patch, half) in enumerate(((1.22, "canvas", .17), (1.44, "ribbon", .18), (1.66, "felt", .18))):
        # On a hanger of wire.
        kit.tube([(LEFT + .35, 1.735, z), (LEFT + .35, 1.655, z), (LEFT + .35 - half, 1.57, z), (LEFT + .35 + half, 1.57, z), (LEFT + .35, 1.655, z)], .005, ("metal", 0, 1, 0, 1), sides=4)
        rows = []
        for y, wide in ((1.60, .45), (1.50, 1.05), (1.15, .92), (.80, 1.02)):
            rows.append([Vector((LEFT + .35 + half * wide * t, y + .05 * (1 - abs(t)) * (y > 1.55), z - .035 * math.cos(t * 1.5) - .012 * math.cos(t * 9 + k) * (y < 1.5))) for t in (-1, -.5, 0, .5, 1)])
        sheet(kit, rows, (patch, 0, 1, 1, 0), -AHEAD, (patch, .1, .9, .9, .1))
    # A low table.
    z0, high = -1.35, .52
    for k in range(2):
        kit.board([(LEFT + .17 + .30 * k, high, z0 - .45), (LEFT + .17 + .30 * k, high + .004, z0 + .45)], RIGHT, UP, .29, .05, uneven=.008)
    for z in (z0 - .36, z0 + .36):
        for a in (.10, .55):
            kit.log((LEFT + a, 0, z), (LEFT + a, high - .02, z), .035, sides=6, bend=.01, step=.5, cut=(False, False), seam=AHEAD)
    book(kit, (LEFT + .30, high + .028, z0 - .15), 1.5, (.28, .32, .05), "albumRed")
    book(kit, (LEFT + .33, high + .079, z0 - .12), 1.9, (.25, .30, .045), "album")


def right_side(kit):
    """The dark room, behind a red curtain, and two posters."""
    x = RIGHT_ - .05
    kit.log((x - .05, 2.25, -1.75), (x - .05, 2.27, .05), .024, .020, bend=.012, step=.6, sides=6)
    rows = []
    for y in (2.22, 1.2, .06):
        rows.append([Vector((x - .07 - .030 * math.cos(t * 2 * math.pi * 6), y, -1.66 + 1.60 * t)) for t in (k / 24 for k in range(25))])
    sheet(kit, rows, ("curtain", 0, 1, 1, 0), -RIGHT, material=ROOM)
    picture(kit, (RIGHT_ - .03, 1.52, .55), .62, .93, "moon", out=-RIGHT, turn=-.03)
    picture(kit, (RIGHT_ - .03, 1.60, 1.24), .58, .87, "foot", out=-RIGHT, turn=.04)


def lamps(kit):
    for x, z in ((-1.05, .35), (1.55, .55)):
        kit.tube([(x, HIGH, z), (x + .01, 2.42, z)], .007, ("leather", 0, 1, 0, .2), sides=4, tone=.5)
        at = Vector((x + .01, 2.24, z))
        kit.lathe([(.190, -.012), (.185, .0), (.046, .12), (.030, .165), (.016, .18)], at, UP, 16, ("shade", 0, 1, 1, 0), ROOM)
        kit.lathe([(0, .12), (.040, .115), (.180, .0), (.190, -.012)], at, UP, 16, ("bulb", .2, .8, .2, .8), ROOM, tone=1.2)
        kit.pillow(at + UP * .035, (.034, .042, .034), ("bulb", .4, .6, .4, .6), 2, across=8, rows=6, tone=1.35)


def door(kit):
    """Behind the camera, where the van waits."""
    for k in range(4):
        kit.board([(.28 + .25 * k, .02, FRONT + .03), (.28 + .25 * k, 2.05 + .01 * rough(k), FRONT + .03)], RIGHT, AHEAD, .243, .06, uneven=.006)
    for y in (.35, 1.70):
        kit.board([(.17, y, FRONT + .08), (1.15, y + .01, FRONT + .08)], UP, AHEAD, .13, .045, uneven=.008)
    for x in (.08, 1.24):
        kit.board([(x, 0, FRONT + .02), (x, 2.12, FRONT + .02)], RIGHT, AHEAD, .14, .14, uneven=.01)
    kit.board([(-.06, 2.17, FRONT + .02), (1.40, 2.16, FRONT + .02)], UP, AHEAD, .15, .16, uneven=.01)
    kit.tube([(1.05, .95, FRONT + .06), (1.05, .97, FRONT + .12), (1.05, 1.08, FRONT + .12), (1.05, 1.10, FRONT + .06)], .012, ("metal", 0, 1, 0, 1), sides=6)


def rug(kit):
    rows = [[Vector((-1.15 + 2.1 * u + .05 * v, .004 + .010 * max(rough(u * 3, v * 3), 0), -.75 + 1.55 * v - .06 * u)) for u in (k / 6 for k in range(7))] for v in (0, .33, .67, 1)]
    sheet(kit, rows, ("rug", 0, 1, 0, 1), UP, material=ROOM)


def make():
    kit = Kit()
    for part in (walls, floor_and_roof, window, board, bench, left_side, right_side, lamps, door, rug):
        part(kit)
    return kit
