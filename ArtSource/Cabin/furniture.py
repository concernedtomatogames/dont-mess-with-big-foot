"""What Bigfoot has at home: a couch that sags under him, an old TV on a stump, and the yogurt machine. All look to +z."""
import math

from mathutils import Matrix, Vector

import sheets
from kit import GLASS, THINGS, WOOD, YOGURT, Kit, clamp, rough, smooth

UP, AHEAD = Vector((0, 1, 0)), Vector((0, 0, 1))


def couch():
    kit = Kit()
    # A frame of logs, like the walls.
    kit.log((-1.72, .30, .60), (1.75, .29, .62), .15, .14, bend=.03)
    kit.log((-1.68, .30, -.62), (1.70, .31, -.62), .15, .15, bend=.03)
    for side in (-1, 1):
        kit.log((side * 1.52, .52, -.86), (side * 1.55, .50, .90), .15, .16, bend=.03)
        kit.log((side * 1.55, .79, -.84), (side * 1.52, .80, .86), .14, .14, bend=.03)
        kit.log((side * 1.50, .06, .62), (side * 1.50, .40, .60), .13, .12, cut=(False, False), bend=.01)
        kit.log((side * 1.50, .06, -.62), (side * 1.46, 1.95, -.80), .13, .10, seam=AHEAD, bend=.04, step=.45)
        kit.pillow((side * 1.53, 1.0, .06), (.23, .13, .78), ("fabric", 0, 1, .03, .97), 3.6, across=16, rows=10, along=2,
                   dent=lambda p: Vector((p.x * (1 + .10 * rough(p.z * 3)), p.y - .05 * math.exp(-((p.z - .3) / .25) ** 2) * (p.y > 0), p.z)))
    kit.log((-1.72, 1.78, -.80), (1.70, 1.74, -.82), .11, .12, bend=.06)
    for y in (.72, 1.2):
        kit.board([(-1.5, y, -.72), (1.5, y + .02, -.76)], (0, 1, 0), (0, 0, -1), .34, .06, uneven=.02)
    kit.board([(-1.45, .42, 0), (1.45, .42, 0)], (0, 0, 1), UP, 1.15, .06)

    # He always sits in the same place, a little to the left.
    def sat(x):
        def dent(p):
            across, ahead = p.x + x + .25, p.z - .05
            deep = .19 * math.exp(-((across / .62) ** 2 + (ahead / .48) ** 2))
            wrinkle = .012 * rough(p.x * 7, p.z * 5) + .02 * rough(p.x * 2, p.z * 2, 4)
            return Vector((p.x, p.y + (wrinkle - deep) * smooth(-.05, .15, p.y) - .05 * math.exp(-(across / .6) ** 2) * (p.y < 0), p.z * (1 + .03 * rough(p.x * 3, 2))))
        return dent

    for side in (-1, 1):
        kit.pillow((side * .69, .66, .06), (.70, .23, .68), ("fabric", 0, 1, 0, 1), 4.2, Matrix.Rotation(math.radians(1.5 * side), 3, "Z"), sat(side * .69),
                   across=24, rows=16, along=0)
        lean = Matrix.Rotation(math.radians(-13), 3, "X") @ Matrix.Rotation(math.radians(3.5 * side), 3, "Z")
        kit.pillow((side * .70, 1.26, -.50), (.68, .52, .21), ("fabric", 1, 0, 0, 1), 3.6, lean,
                   lambda p, side=side: Vector((p.x, p.y + .035 * rough(p.x * 2.5, side), p.z - .09 * math.exp(-(((p.x + side * .5) / .5) ** 2 + (p.y / .4) ** 2)) * smooth(0, .15, p.z))),
                   across=24, rows=16, along=0)
    return kit


def tv():
    kit = Kit()
    kit.log((0, 0, 0), (.02, .58, .01), .50, .44, seam=-AHEAD, bend=.0, cut=(False, False), sides=10, step=.3, start=4.2, row=sheets.LOGS[0])
    tilt = Matrix.Rotation(math.radians(2.5), 3, "Z") @ Matrix.Rotation(math.radians(5), 3, "Y")
    base = Vector((0, .60, 0))

    def at(x, y, z):
        return base + tilt @ Vector((x, y, z))

    for x in (-.5, .5):
        for z in (-.22, .24):
            kit.tube([at(x, .0, z), at(x * .92, .12, z * .9)], [.03, .045], ("bezel", 0, .2, 0, 1))
    kit.pillow(at(0, .56, -.02), (.70, .47, .36), ("enamel", 0, 1, 0, 1), 7, tilt, across=28, rows=14)
    kit.pillow(at(0, .56, .30), (.635, .405, .07), ("bezel", 0, 1, 0, 1), 7, tilt, across=24, rows=8)

    # Its round glass, in a grid so that the paint of the screen is on the front only.
    def sheet(x, y, wide, tall, z, bulge, name, count, power):
        made = []
        for i in range(count + 1):
            for j in range(count + 1):
                a, b = 2 * i / count - 1, 2 * j / count - 1
                far = (abs(a) ** power + abs(b) ** power) ** (1 / power)
                most = max(abs(a), abs(b), 1e-6)
                p, q = a * most / max(far, 1e-6), b * most / max(far, 1e-6)
                round_ = bulge * (1 - .5 * (p * p + q * q))
                made.append((kit.vertex(at(x + p * wide, y + q * tall, z + round_), tilt @ Vector((p * bulge * 1.6 / wide, q * bulge * 1.6 / tall, 1))),
                             sheets.patch_uv(name, .5 - a * .5 if name == "dial" else .5 + a * .5, .5 + b * .5)))
        for i in range(count):
            for j in range(count):
                ring = [made[i * (count + 1) + j], made[(i + 1) * (count + 1) + j], made[(i + 1) * (count + 1) + j + 1], made[i * (count + 1) + j + 1]]
                kit.face([one[0] for one in ring], [one[1] for one in ring], THINGS)

    sheet(-.155, .56, .41, .335, .374, .05, "screen", 14, 3.6)
    sheet(.445, .42, .125, .20, .372, .004, "grille", 2, 9)
    for y in (.84, .69):
        kit.lathe([(.062, 0), (.058, .045), (.045, .055), (0, .055)], at(.445, y, .36), tilt @ AHEAD, 12, ("copper", 0, 1, .4, .7))
        kit.tube([at(.445, y - .035, .42), at(.445, y + .035, .42)], .011, ("bezel", 0, .1, 0, 1), sides=5)
    kit.lathe([(.12, -.02), (.10, .04), (.05, .07), (0, .075)], at(0, 1.02, -.08), tilt @ UP, 12, ("bezel", 0, 1, .2, .8))
    for side, reach, bend in ((-1, .62, 0), (1, .55, .16)):
        tip = at(side * (.42 + bend), 1.05 + reach, -.12)
        kit.tube([at(side * .03, 1.07, -.08), at(side * .24, 1.07 + reach * .52, -.10), tip], [.014, .011, .008], ("metal", 0, 1, .3, .6), sides=5)
        kit.pillow(tip, (.026, .026, .026), ("copper", 0, 1, .4, .7), 2, across=8, rows=5)
    # A knot of wire keeps the bent one up.
    kit.tube([at(.235, 1.07 + .25, -.13), at(.27, 1.07 + .29, -.07), at(.235, 1.07 + .33, -.12)], .017, ("copper", 0, 1, .4, .7), sides=5)
    return kit


def yogurt_machine():
    kit = Kit()
    # A counter of logs and boards.
    for x in (-.70, .70):
        for z in (-.36, .36):
            kit.log((x, 0, z), (x * .98, .84, z), .095, .085, bend=.02, cut=(False, False), seam=Vector((-x, 0, -z)), step=.42)
    kit.log((-.86, .27, .37), (.84, .30, .37), .06, .055, bend=.03, step=.6)
    kit.log((-.84, .28, -.37), (.84, .27, -.37), .06, .06, bend=.03, step=.6)
    for number in range(3):
        z = -.35 + number * .35
        kit.board([(-.88 + .03 * rough(number), .88, z), (0, .87 + .01 * rough(number, 3), z), (.88 + .03 * rough(number, 2), .885, z)], (0, 0, 1), UP, .335, .085,
                  uneven=.012, bevel=.016)

    # The boiler, with a jar full of yogurt on top.
    drum = Vector((-.34, .92, -.04))
    kit.lathe([(.36, 0), (.43, .02), (.44, .06), (.415, .09)], drum, UP, 22, ("copper", 0, 1, .0, .25))
    kit.lathe([(.415, .08), (.425, .30), (.42, .55), (.40, .66)], drum, UP, 22, ("metal", 0, 1, 0, 1), wave=.02)
    kit.lathe([(.40, .64), (.44, .66), (.44, .71), (.36, .77), (.31, .79), (.31, .84), (.27, .84)], drum, UP, 22, ("copper", 0, 1, .25, .8))
    kit.lathe([(.0, .80), (.255, .80), (.285, .90), (.285, 1.13), (.27, 1.17), (.19, 1.215), (.10, 1.20), (0, 1.24)], drum, UP, 18, material=YOGURT, wave=.03)
    kit.lathe([(.30, .83), (.315, .92), (.315, 1.30), (.26, 1.40)], drum, UP, 18, ("metal", 0, 1, 0, 1), GLASS)
    kit.lathe([(.27, 1.385), (.31, 1.39), (.31, 1.44), (.22, 1.52), (.09, 1.56), (.05, 1.57)], drum, UP, 18, ("enamel", 0, 1, .15, .9))
    kit.pillow(drum + Vector((0, 1.61, 0)), (.07, .06, .07), ("copper", 0, 1, .3, .8), 2, across=10, rows=6)
    # The gauge.
    face = drum + Vector((.02, .38, .40))
    kit.lathe([(.145, 0), (.15, .035), (.12, .05), (.118, .035)], face, AHEAD, 18, ("copper", 0, 1, .4, .6))
    ring = [face + Vector((.12 * math.cos(2 * math.pi * k / 18), .12 * math.sin(2 * math.pi * k / 18), .036)) for k in range(18)]
    kit.flat(ring, [sheets.patch_uv("dial", .5 + .44 * math.cos(2 * math.pi * k / 18), .5 + .44 * math.sin(2 * math.pi * k / 18)) for k in range(18)], THINGS, out=AHEAD)

    # A pipe goes over to the tap.
    top = drum + Vector((.38, .52, .02))
    kit.tube([top, top + Vector((.16, .02, 0)), top + Vector((.27, .10, 0)), top + Vector((.30, .26, 0)), top + Vector((.38, .38, .02)), top + Vector((.49, .36, .05)),
              top + Vector((.53, .24, .08))], .045, ("copper", 0, 1, .35, .65), sides=10)
    tap = top + Vector((.53, .16, .08))
    # From the bottom up, like everything the lathe makes. The other way around its faces look inwards.
    kit.lathe([(.0, -.20), (.045, -.20), (.05, -.13), (.085, -.10), (.095, .0), (.085, .10), (.05, .12)], tap, UP, 14, ("enamel", 0, 1, .8, .2))
    # The lever is a single bent rod.
    kit.tube([tap + Vector(at) for at in ((0, .02, .08), (0, .035, .135), (.002, .055, .175), (.007, .095, .203), (.013, .145, .22), (.02, .20, .24))],
             [.022, .022, .021, .020, .018, .016], ("metal", 0, .3, .2, .6))
    kit.pillow(tap + Vector((.02, .23, .25)), (.05, .05, .05), ("enamel", 0, .5, .3, .7), 2, across=10, rows=6)
    # It never closes well.
    kit.lathe([(0, -.39), (.017, -.38), (.026, -.34), (.024, -.27), (.030, -.18), (.0, -.18)], tap, UP, 9, material=YOGURT)

    # The bucket under it, full to the rim.
    pail = Vector((tap.x, .925, tap.z))
    kit.lathe([(0, .0), (.125, .0), (.150, .13), (.158, .20), (.140, .20), (.135, .17)], pail, UP, 14, (sheets.PLANKS[2], .4, 1.35, .06, .36), WOOD, tone=.95)
    for y in (.045, .145):
        r = .125 + .035 * y / .2
        kit.lathe([(r + .004, y - .018), (r + .014, y - .012), (r + .016, y + .012), (r + .006, y + .018)], pail, UP, 14, ("metal", 0, 1, .4, .6))
    kit.lathe([(.143, .165), (.12, .195), (.07, .205), (.03, .235), (0, .24)], pail, UP, 14, material=YOGURT, wave=.05)

    # And what ran over it: down the front of the counter and onto the floor.
    kit.drop((pail.x, .925, .30), (.17, .17), 3, .03)
    for number, (x, long, r) in enumerate(((pail.x - .07, .34, .026), (pail.x + .02, .52, .032), (pail.x + .10, .20, .022))):
        kit.tube([(x, .935, .47), (x, .93, .525), (x, .90, .548), (x + .01, .90 - long * .6, .55), (x + .012, .90 - long, .552), (x + .012, .87 - long, .552)],
                 [r * .8, r, r, r * .7, r * 1.15, r * .4], ("metal", 0, 1, 0, 1), YOGURT, 7)
    kit.drop((pail.x + .02, .004, .60), (.17, .12), 7, .028)
    return kit


MODELS = {"Couch": couch, "TV": tv, "YogurtMachine": yogurt_machine}
