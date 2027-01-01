"""The shapes of the hats: two that the photographers win, of felt and of straw, and two that everyone has from the start, a knitted
beanie and a bucket hat. Coordinates are Unity's, in meters, and each hat starts at the height 0, around the y axis. The studio uses
the same shapes to hang them on its wall. build_outfits.py finds the size for each head."""
import math
import os
import sys

from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Things"), os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
from kit import clamp, rough, to_blender  # noqa: E402
from things import AHEAD, RIGHT, THINGS, UP, around, sheet  # noqa: E402

# Where a hat sits: on his hair, a little to the back so that his face stays in view.
HEAD = Vector((0, 1.640, .006))
LEAN = math.radians(-8)


def move(kit, start, place, turn=Matrix.Identity(3)):
    """Moves everything made since start, a number of points."""
    for k in range(start, len(kit.part.points)):
        p, n = kit.part.points[k], kit.part.normals[k]
        kit.part.points[k] = to_blender(Vector(place) + turn @ Vector((-p.x, p.z, -p.y)))
        kit.part.normals[k] = to_blender(turn @ Vector((-n.x, n.z, -n.y)))


def rings(kit, profile, paint, shape, sides, sharp=45):
    """Turns a profile of (radius, height) around, and shape(c, s, radius, height) moves each point. Going up, and in on
    the top, it looks out."""
    name, turns, v0, v1 = paint
    lengths = [0.0]
    for a, b in zip(profile, profile[1:]):
        lengths.append(lengths[-1] + math.dist(a, b))
    points = [[shape(*around(k, sides), r, y) for k in range(sides)] for r, y in profile]
    steps = []
    for a, b in zip(points, points[1:]):
        line = []
        for k in range(sides):
            across = a[(k + 1) % sides] + b[(k + 1) % sides] - a[k - 1] - b[k - 1]
            line.append((b[k] - a[k]).cross(across).normalized())
        steps.append(line)
    for i in range(len(points) - 1):
        rows = []
        for end in (i, i + 1):
            row = []
            for k in range(sides + 1):
                j = k % sides
                normal = steps[i][j]
                other = steps[end - 1][j] if 0 < end == i else (steps[end][j] if end == i + 1 < len(steps) else None)
                if other is not None and other.dot(normal) > math.cos(math.radians(sharp)):
                    normal = (normal + other).normalized()
                # The paint goes forth and back, so there is no seam.
                u = abs((k / sides * turns + 1) % 2 - 1)
                row.append((kit.vertex(points[end][j], normal), sheets.patch_uv(name, u, v0 + (v1 - v0) * lengths[end] / lengths[-1])))
            rows.append(row)
        for k in range(sides):
            ring = [rows[0][k], rows[0][k + 1], rows[1][k + 1], rows[1][k]]
            if profile[i + 1][0] < 1e-4:
                ring = ring[:3]
            elif profile[i][0] < 1e-4:
                ring = ring[1:]
            kit.face([one[0] for one in ring], [one[1] for one in ring], sheets.owner(name))


def felt_hat(kit):
    """The hat of somebody who has seen many films about archaeologists. Its crown starts at the height 0."""
    def crown(c, s, r, y):
        # Two fingers pinched it in front, and the top has a fold from the front to the back.
        pinch = 1 - .20 * clamp(y / .15) * clamp(s) ** 3
        fold = .034 * clamp((y - .12) / .05) * math.exp(-(c * r / .060) ** 2)
        return Vector((c * r * (1 - .12 * clamp(y / .17) * abs(s)), y - fold + .012 * s * clamp(y / .17), s * r * 1.06 * pinch))

    def brim(c, s, r, y):
        far = clamp((r - .2) / .14)
        return Vector((c * r, y + far * (.060 * c * c - .030 * max(s, 0) ** 2 - .006), s * r * 1.08))

    sides = 18
    rings(kit, [(.214, -.004), (.210, .050), (.200, .105), (.176, .158), (.110, .182), (.030, .180), (.0, .180)], ("felt", 4, .05, .95), crown, sides)
    # The band, with a knot on one side.
    rings(kit, [(.2165, .004), (.2145, .044)], ("ribbon", 4, .02, .98), crown, sides)
    kit.pillow((.222, .026, .0), (.008, .018, .026), ("ribbon", .2, .5, .1, .9), 4, across=6, rows=4)
    rings(kit, [(.344, .006), (.338, .012), (.212, .0)], ("felt", 4, .0, .5), brim, sides)
    # From below. It is closed, or the sky would show between the hat and his hair.
    rings(kit, [(.0, .03), (.210, -.004), (.344, .006)], ("felt", 4, .5, .1), brim, sides)


def straw_hat(kit):
    """A gardener's hat that has been in the sun, in the rain and under somebody."""
    def crown(c, s, r, y):
        bump = 1 + .03 * rough(c * 1.5, s * 1.5, y * 9)
        return Vector((c * r * bump, y, s * r * 1.04 * bump))

    def brim(c, s, r, y):
        far = clamp((r - .2) / .22)
        wave = .030 * rough(c * 1.4, s * 1.4, 3) * far
        edge = 1 + (.035 * rough(c * 9, s * 9, 7) if r > .40 else 0)
        return Vector((c * r * edge, y - .050 * far * far + .028 * far * s + wave, s * r * 1.02 * edge))

    sides = 20
    rings(kit, [(.216, -.004), (.212, .070), (.194, .125), (.135, .165), (.0, .178)], ("straw", 6, .0, 1), crown, sides, sharp=60)
    rings(kit, [(.2195, .002), (.2160, .046)], ("ribbon", 4, .02, .98), crown, sides)
    for way, long in ((-1, .13), (1, .10)):
        # The ends of the ribbon fall over the brim behind.
        start = Vector((way * .012, .026, -.226))
        rows = [[start + Vector((way * .05 * t * t + side * (.016 + .006 * t), -.018 * t - .030 * t * t, -long * t)) for side in (-1, 1)] for t in (0, .5, 1)]
        sheet(kit, rows, ("ribbon", 0, .5, .0, 1), UP, ("ribbon", 0, .5, 0, 1))
    rings(kit, [(.425, -.004), (.320, .004), (.214, .0)], ("straw", 6, 1, .15), brim, sides)
    rings(kit, [(.0, .03), (.212, -.004), (.320, -.002), (.425, -.006)], ("straw", 6, .15, 1), brim, sides)
    # A sunflower, because he can't help it.
    center, out = Vector((.198, .050, .110)), Vector((.86, .25, .44)).normalized()
    across = UP.cross(out).normalized()
    up = out.cross(across)
    for k in range(9):
        c, s = around(k, 9)
        way, side = across * c + up * s, up * c - across * s
        rows = [[center + way * .014 - side * .009, center + way * .014 + side * .009], [center + way * .036 - side * .012 + out * .010, center + way * .036 + side * .012 + out * .010],
                [center + way * .056 - side * .002 + out * .004, center + way * .056 + side * .002 + out * .004]]
        sheet(kit, rows, ("petal", 0, 1, 0, 1), out)
    kit.lathe([(.022, .004), (.016, .014), (0, .017)], center, out, 8, ("seeds", 0, 1, 0, .25))


def beanie(kit):
    """Thick knitted wool with a fold all around and a pompom. It has been washed too hot and then stretched again."""
    def shape(c, s, r, y):
        high = clamp((y - .07) / .13)
        # It is a little too tall, so its top falls to the back.
        return Vector((c * r + .006 * high * high, y + .006 * rough(c * 1.3, s * 1.3, 5) * clamp(y / .05), s * r * 1.05 - .022 * high * high))

    sides = 20
    rings(kit, [(.209, .050), (.209, .095), (.198, .135), (.170, .170), (.120, .194), (.060, .206), (.0, .209)], ("wool", 2, .02, .98), shape, sides, sharp=70)
    # The fold, thick and round at both of its edges.
    rings(kit, [(.207, -.002), (.222, .004), (.226, .034), (.222, .064), (.207, .071)], ("woolFold", 2, .0, 1), shape, sides, sharp=80)
    rings(kit, [(.0, .03), (.207, -.002)], ("woolFold", 2, .5, .1), shape, sides)

    def fluffy(p):
        return p * (1 + .11 * rough(p.x * 60, p.y * 60, p.z * 60))
    kit.pillow((.006, .232, -.024), (.050, .046, .050), ("tuft", 0, 1, 0, 1), 2, across=12, rows=8, dent=fluffy)


def bucket_hat(kit):
    """Cotton with big flowers, and a brim with rows of stitches."""
    def crown(c, s, r, y):
        return Vector((c * r, y + .004 * rough(c * 1.6, s * 1.6, 2), s * r * 1.05))

    def brim(c, s, r, y):
        far = clamp((r - .215) / .1)
        return Vector((c * r, y + far * (.010 * rough(c * 1.5, s * 1.5, 8) + .012 * s), s * r * 1.05))

    sides = 20
    rings(kit, [(.215, -.002), (.208, .060), (.198, .118), (.186, .142), (.150, .152), (.0, .158)], ("flowers", 2, .02, .98), crown, sides, sharp=50)
    rings(kit, [(.217, .000), (.2155, .018)], ("hem", 4, .55, .95), crown, sides)
    rings(kit, [(.309, -.052), (.302, -.043), (.262, -.019), (.213, .004)], ("hem", 4, .0, 1), brim, sides, sharp=60)
    rings(kit, [(.0, .03), (.213, -.004), (.262, -.026), (.309, -.052)], ("hem", 4, 1, .0), brim, sides, sharp=60)


def fold_up(kit, start, side, turn=1.0, wide=.62):
    """Folds the brim up against the crown on one side, an angle from +x to +z. Somebody keeps a feather there."""
    edge = .222
    for k in range(start, len(kit.part.points)):
        b, m = kit.part.points[k], kit.part.normals[k]
        p, n = Vector((-b.x, b.z, -b.y)), Vector((-m.x, m.z, -m.y))
        far = math.hypot(p.x, p.z)
        if far <= edge:
            continue
        angle = math.atan2(p.z, p.x)
        away = (angle - side + math.pi) % (2 * math.pi) - math.pi
        bend = turn * math.exp(-(away / wide) ** 2)
        out = Vector((p.x / far, 0, p.z / far))
        spin = Matrix.Rotation(bend, 3, out.cross(UP))
        foot = out * edge
        kit.part.points[k] = to_blender(foot + spin @ (p - foot))
        kit.part.normals[k] = to_blender(spin @ n)


def wear(kit, hat, size=1.085, high=1.0, place=HEAD, fold=None, lean=LEAN):
    """Puts a hat on a head."""
    start = len(kit.part.points)
    hat(kit)
    if fold is not None:
        fold_up(kit, start, fold)
    move(kit, start, place, Matrix.Rotation(lean, 3, "X") @ Matrix.Diagonal((size, high, size)))
