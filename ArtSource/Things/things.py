"""The shapes of the small things. All of them have very few triangles and only one level of detail, because the paint does most of
the work. Coordinates are Unity's, in meters: x is right, y is up and z is forward.

What the photographers throw stands on the ground at the origin. What Bigfoot carries has the origin where his hand holds it.
"""
import json
import math
import os
import sys

from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
from kit import Kit, clamp, rough, smooth  # noqa: E402

UP, AHEAD, RIGHT = Vector((0, 1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))
THINGS = "Autumn_Things"


def around(k, count, turn=0.0):
    angle = 2 * math.pi * (k + turn) / count
    return math.cos(angle), math.sin(angle)


def sheet(kit, rows, paint, normals=None, both=None, material=THINGS):
    """A curved surface through rows of points. both is the paint of its other side, 3 mm away in the middle and joined at the edges."""
    name, u0, u1, v0, v1 = paint
    count, wide = len(rows), len(rows[0])
    looks = []
    for i in range(count):
        line = []
        for j in range(wide):
            a = rows[min(i + 1, count - 1)][j] - rows[max(i - 1, 0)][j]
            b = rows[i][min(j + 1, wide - 1)] - rows[i][max(j - 1, 0)]
            line.append(a.cross(b).normalized())
        looks.append(line)
    sign = 1 if normals is None else (1 if looks[count // 2][wide // 2].dot(normals) > 0 else -1)

    def away(i, j):
        return .0015 if both and 0 < i < count - 1 and 0 < j < wide - 1 else 0

    for side, (name, u0, u1, v0, v1) in ((sign, paint), *([(-sign, both)] if both else [])):
        made = [[(kit.vertex(rows[i][j] + looks[i][j] * side * away(i, j), looks[i][j] * side), sheets.patch_uv(name, u0 + (u1 - u0) * j / (wide - 1), v0 + (v1 - v0) * i / (count - 1)))
                 for j in range(wide)] for i in range(count)]
        for i in range(count - 1):
            for j in range(wide - 1):
                ring = [made[i][j], made[i][j + 1], made[i + 1][j + 1], made[i + 1][j]]
                kit.face([one[0] for one in ring], [one[1] for one in ring], material)


def plate(kit, outline, thick, top, side, place, bevel=.0, under=None, material=THINGS):
    """A flat thing with an outline of (a, b). place(a, b, height) says where each point is, and top(a, b) gives its paint."""
    count = len(outline)
    turn = 1 if sum(a[0] * b[1] - a[1] * b[0] for a, b in zip(outline, outline[1:] + outline[:1])) > 0 else -1
    inner, within = [], []
    for a, p, b in zip(outline[-1:] + outline[:-1], outline, outline[1:] + outline[:1]):
        before, after = (Vector(p) - Vector(a)).normalized(), (Vector(b) - Vector(p)).normalized()
        inwards = Vector((-before.y - after.y, before.x + after.x)).normalized() * turn
        inner.append(tuple(Vector(p) + inwards * bevel))
        within.append(Vector(p) + inwards * .01)
    out = (place(0, 0, 1) - place(0, 0, 0)).normalized()
    half = thick / 2

    def face(ring, height, way, paint):
        made = [(kit.vertex(place(a, b, height), way), paint(a, b)) for a, b in ring]
        for corners in tessellate_polygon([[Vector((a, b, 0)) for a, b in ring]]):
            kit.face([made[k][0] for k in corners], [made[k][1] for k in corners], material)

    face(inner, half, out, top)
    face(inner if under else outline, -half, -out, under or top)
    name, u0, u1, v0, v1 = side
    lengths = [0.0]
    for a, b in zip(outline, outline[1:] + outline[:1]):
        lengths.append(lengths[-1] + math.dist(a, b))
    for k in range(count):
        n = (k + 1) % count
        a, b = Vector(outline[k]), Vector(outline[n])
        wall = (place(*b, 0) - place(*a, 0)).cross(out).normalized()
        if wall.dot(place(*((a + b) / 2), 0) - place(*((within[k] + within[n]) / 2), 0)) < 0:
            wall = -wall
        u = [u0 + (u1 - u0) * lengths[k + e] / lengths[-1] for e in (0, 1)]
        low = (-half, half - bevel * .8)
        ring = [(a, low[0], u[0], v0), (b, low[0], u[1], v0), (b, low[1], u[1], v1), (a, low[1], u[0], v1)]
        kit.face([kit.vertex(place(*p, h), wall) for p, h, _, _ in ring], [sheets.patch_uv(name, clamp(x), y) for _, _, x, y in ring], sheets.owner(name))
        if bevel:
            slope = (wall + out).normalized()
            kit.face([kit.vertex(place(*p, h), slope) for p, h in ((a, low[1]), (b, low[1]), (inner[n], half), (inner[k], half))],
                     [top(*p) for p in (a, b, inner[n], inner[k])], material)


# ---------------------------------------------------------------- what the photographers throw

def toy():
    """A rubber chicken, limp and surprised."""
    kit = Kit()
    path = [(0, .032, -.060), (.002, .040, -.030), (.000, .043, .010), (-.004, .037, .046), (-.012, .029, .078), (-.020, .028, .112), (-.014, .034, .142)]
    kit.tube(path, [.010, .032, .041, .031, .0165, .0145, .018], ("rubber", 0, .80, 0, 1), sides=8)
    head = Vector((-.008, .038, .164))
    turn = Matrix.Rotation(math.radians(14), 3, "Y")
    kit.pillow(head, (.024, .025, .029), ("rubber", .86, 1, 0, 1), 2, turn, across=8, rows=5)
    # A beak that stays open, where the squeak comes out.
    for side, drop in ((1, .010), (-1, -.016)):
        kit.lathe([(.0125, 0), (.008, .018), (0, .034)], head + turn @ Vector((0, .001 * side, .020)), turn @ Vector((0, drop * 12, 1)).normalized(), 5,
                  ("rubberOrange", 0, 1, .2, 1))
    # The comb and the wattles.
    for z, high in ((-.014, .020), (.002, .026), (.017, .019)):
        kit.pillow(head + turn @ Vector((0, .024, z)), (.0055, high * .8, .0105), ("rubberRed", 0, 1, 0, 1), 2, turn, across=4, rows=4)
    kit.pillow(head + turn @ Vector((0, -.022, .020)), (.006, .014, .008), ("rubberRed", 0, 1, 0, 1), 2, turn, across=4, rows=3)
    for side in (-1, 1):
        # Round eyes that look at nobody.
        out = turn @ Vector((side, .25, .35)).normalized()
        place = head + turn @ Vector((side * .019, .010, .012))
        up = (UP - out * UP.dot(out)).normalized()
        across = up.cross(out)
        ring = [place + out * .005 + (across * c + up * s) * .0095 for c, s in (around(k, 8) for k in range(8))]
        kit.flat(ring, [sheets.patch_uv("eye", .5 + .47 * c * side, .5 + .47 * s) for c, s in (around(k, 8) for k in range(8))], THINGS, 1.25, out=out)
        # Wings pressed against the body.
        kit.pillow((side * .037, .044, .004), (.009, .018, .034), ("rubber", .12, .55, .1, .9), 2, Matrix.Rotation(math.radians(-12 * side), 3, "Z"),
                   across=5, rows=3)
        # Legs as long as the rest of it, and flat feet.
        knee, foot = Vector((side * .024, .012, -.108)), Vector((side * (.040 + .012 * (side > 0)), .008, -.158 - .010 * side))
        kit.tube([(side * .014, .026, -.045), knee, foot], [.011, .0065, .006], ("rubberOrange", 0, 1, 0, 1), sides=5)
        way = (foot - knee).normalized()
        aside = way.cross(UP).normalized()
        toes = [(-.35, 0), (-1.25, .8), (-.5, .62), (0, 1.25), (.5, .62), (1.25, .8), (.35, 0)]
        plate(kit, [(a * .019, b * .028) for a, b in toes], .005, lambda a, b: sheets.patch_uv("rubberOrange", .5 + a * 14, .25 + b * 18),
              ("rubberOrange", 0, 1, .1, .3), lambda a, b, h, foot=foot, way=way, aside=aside: foot + aside * a + way * b + UP * (h - .004))
    return kit


def banana():
    """Only its skin, which fell with the stalk up."""
    kit = Kit()
    top = Vector((.004, .066, 0))
    for number, (turn, long, curl) in enumerate(((20, .158, .0), (112, .140, .035), (196, .165, .0), (288, .134, .012))):
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        way, side = Vector((c, 0, s)), Vector((-s, 0, c))
        rows = []
        for i in range(6):
            t = i / 5
            # From the stalk out and down, flat on the ground, and up again at the tip.
            out = long * (t * .90 + .10 * math.sin(t * math.pi))
            high = .066 * max(1 - t / .68, 0) ** 1.6 + .006 + curl * smooth(.62, 1, t) ** 1.5
            half = .013 + .021 * math.sin(math.pi * clamp(t * .80 + .12)) ** .8 if i < 5 else .004
            line = []
            for j in (-1, 0, 1):
                sag = -.0085 * abs(j) * (1 - .55 * t)
                line.append(top * (1 - t) + way * out + side * j * half + UP * (high - top.y * (1 - t) + sag + .003 * rough(number * 3, i * 2, j)))
            rows.append(line)
        sheet(kit, rows, ("bananaSkin", 0, 1, .16, 1), UP, ("bananaInside", 0, 1, 0, 1))
    kit.tube([top + Vector((0, -.006, 0)), top + Vector((.002, .018, .001)), top + Vector((.012, .040, .002))], [.0125, .0075, .0085], ("bananaSkin", 0, 1, .02, .12),
             sides=6)
    return kit


BONE = [(.118, .0), (.128, .032), (.151, .050), (.131, .076), (.098, .064), (.074, .034)]


def treat():
    """A biscuit in the shape of a bone."""
    kit = Kit()
    half = [(a, b) for a, b in BONE if b > 0]
    outline = [(BONE[0][0], 0)] + half + [(-a, b) for a, b in half[::-1]] + [(-BONE[0][0], 0)] + [(-a, -b) for a, b in half] + [(a, -b) for a, b in half[::-1]]
    plate(kit, outline, .034, lambda a, b: sheets.patch_uv("biscuit", .5 + a / .32, .5 + b / .32), ("flour", 0, 1, 0, 1),
          lambda a, b, h: Vector((a * 1.04, .017 + h + .0015 * rough(a * 30, b * 30), b * 1.04)), bevel=.010)
    return kit


def cutout():
    """Bigfoot in cardboard, 3 m tall, with a strut behind. draw_cutout.py draws him and says where to cut."""
    kit = Kit()
    with open(os.path.join(HERE, "cutout.json"), encoding="utf-8") as file:
        cut = json.load(file)
    share, high = 1 / cut["high"], max(b for _, b in cut["outline"])

    def front(a, b):
        return .5 + a * share - cut["first"] / 1024, (b + cut["below"]) * share

    def back(a, b):
        return .765 + .22 * (a / 2.6 + .5), (b + cut["below"]) * share

    def bent(a, b, h):
        # It never got quite flat again where it was folded, and seen from its front its right is our left.
        return Vector((-a, b, h + .05 * math.sin(b / high * math.pi) - .10 * b / high + .02 * rough(a, b * .6)))

    plate(kit, [tuple(p) for p in cut["outline"]], .030, front, ("cardboard", 0, 1, .48, .52), bent, under=back, material="Autumn_Cutout")
    # The strut: a flap that opens at his back, with tape.
    top, foot = 1.75, -.62
    for side in (-1, 1):
        kit.flat([(side * .012, top, -.04), (side * .012, .0, foot), (side * .012, .0, -.02)],
                 [back(0, top), back(.9, 0), back(.1, 0)], "Autumn_Cutout", .95, out=Vector((side, 0, 0)))
    kit.flat([(-.16, top + .03, -.055), (.16, top + .05, -.055), (.16, top - .30, -.045), (-.16, top - .31, -.045)],
             [sheets.patch_uv("flour", x, y) for x, y in ((0, .8), (1, .8), (1, 1), (0, 1))], THINGS, 1.2, out=Vector((0, 0, -1)))
    return kit


# ---------------------------------------------------------------- what Bigfoot carries

def watering_can():
    """Tin with the orange paint of his TV, dented, and as big as he is."""
    kit = Kit()
    base = Vector((0, -.47, 0))
    kit.lathe([(0, .0), (.172, .0), (.182, .018), (.176, .045)], base, UP, 12, ("copper", 0, 1, 0, .3))
    kit.lathe([(.176, .040), (.180, .15), (.170, .27), (.150, .335)], base, UP, 12, ("enamel", 0, 1, 0, 1), wave=.05)
    kit.lathe([(.150, .330), (.163, .338), (.160, .356), (.140, .356), (.136, .30), (0, .285)], base, UP, 12, ("metal", 0, 1, .3, .9))
    # Half of its mouth is closed, so that nothing falls out when it leans.
    half = [(math.cos(a) * .148, math.sin(a) * .148) for a in (math.pi * k / 6 for k in range(7))]
    kit.flat([base + Vector((x, .357, z)) for x, z in half], [sheets.patch_uv("enamel", .5 + x * 1.5, .3 + z * 2) for x, z in half], sheets.owner("enamel"), out=UP)
    # The spout, with its rose.
    kit.tube([base + Vector(p) for p in ((0, .085, .155), (0, .15, .265), (0, .27, .36), (0, .385, .455))], [.050, .038, .030, .026], ("enamel", 0, 1, .2, .8), sides=7)
    nose, way = base + Vector((0, .375, .447)), Vector((0, .42, .58)).normalized()
    kit.lathe([(.027, 0), (.036, .028), (.078, .070), (.080, .084)], nose, way, 10, ("copper", 0, 1, .2, .7))
    kit.lathe([(.080, .084), (.045, .100), (0, .106)], nose, way, 10, ("metal", 0, 1, .55, .95))
    kit.tube([base + Vector((0, .32, .145)), base + Vector((0, .315, .385))], .010, ("metal", 0, 1, .4, .6), sides=5)
    # His hand goes around the top of the handle, at the origin.
    kit.tube([base + Vector(p) for p in ((0, .335, .125), (0, .425, .085), (0, .470, .0), (0, .445, -.095), (0, .335, -.205), (0, .19, -.235), (0, .10, -.172))],
             [.016, .019, .022, .020, .017, .015, .014], ("copper", 0, 1, .3, .7), sides=6)
    return kit


def spoon():
    """Carved from one piece of wood, long enough for the bucket, with yogurt still on it."""
    kit = Kit()
    row = sheets.PLANKS[2]
    kit.tube([(0, .20, .012), (0, .13, .004), (0, 0, 0), (.004, -.22, .004), (0, -.43, .012)], [.022, .026, .019, .017, .021], (row, .2, .95, .08, .24), sides=6, tone=1.06)

    def hollow(p):
        return Vector((p.x, p.y, p.z - .030 * math.exp(-((p.x / .045) ** 2 + (p.y / .070) ** 2)) * (p.z > 0)))

    kit.pillow((0, -.53, .020), (.070, .115, .026), (row, .3, .6, .05, .30), 2.2, dent=hollow, across=10, rows=7, tone=1.06)
    kit.pillow((.004, -.552, .027), (.047, .066, .015), ("metal", 0, 1, 0, 1), 2, across=8, rows=4, material="Autumn_Yogurt")
    return kit


def basket():
    """Woven by somebody with very big fingers. What he gathered shows over its edge."""
    kit = Kit()
    base = Vector((0, -.50, 0))
    kit.lathe([(0, .0), (.150, .0), (.192, .060), (.214, .140), (.222, .205), (.205, .205), (.190, .10), (0, .09)], base, UP, 12, ("wicker", 0, 1, .05, 1), sharp=70, wave=.05)
    # A twisted edge.
    count = 12
    ring = [base + Vector((.215 * c, .205 + .007 * (-1) ** k, .215 * s)) for k in range(count + 1) for c, s in [around(k, count)]]
    kit.tube(ring, .019, ("straw", 0, 1, 0, .35), sides=4)
    arc = [base + Vector((.212 * math.cos(a), .200 + .300 * math.sin(a) ** .8, .006 * math.sin(a * 5))) for a in (math.pi * k / 9 for k in range(10))]
    kit.tube(arc, [.017, .016, .016, .018, .021, .021, .018, .016, .016, .017], ("straw", 0, 1, .4, .8), sides=5)
    # Mushrooms, berries and a piece of honeycomb.
    for x, z, size, lean in ((-.085, .055, 1.0, 14), (-.02, .115, .8, -18), (.01, -.10, .9, 10)):
        turn = Matrix.Rotation(math.radians(lean), 3, "Z") @ Matrix.Rotation(math.radians(lean * .8), 3, "X")
        at = base + Vector((x, .175, z))
        kit.lathe([(.022 * size, -.03), (.019 * size, .03)], at, turn @ UP, 6, ("bananaInside", 0, 1, 0, 1))
        kit.lathe([(0, .018), (.056 * size, .022), (.060 * size, .036), (.040 * size, .064), (0, .076)], at, turn @ UP, 8, ("tomato", 0, .22, 0, .6))
    for k, (x, z) in enumerate(((.085, .075), (.115, .035), (.075, .025), (.125, .085), (.095, .050), (.050, .060))):
        kit.pillow(base + Vector((x, .188 + .032 * (k == 4), z)), (.025, .024, .025), ("metal", 0, 1, 0, 1), 2, across=5, rows=3, material="Autumn_Berry")
    kit.pillow(base + Vector((.095, .195, -.070)), (.055, .040, .024), ("petal", 0, 1, 0, 1), 6, Matrix.Rotation(math.radians(24), 3, "X"), across=6, rows=4)
    return kit


MODELS = {"Toy": toy, "Banana": banana, "Treat": treat, "Cutout": cutout, "WateringCan": watering_can, "Spoon": spoon, "Basket": basket}
