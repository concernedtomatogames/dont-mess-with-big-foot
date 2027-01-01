"""Makes the glasses that the photographers can wear. Each .blend has one pair, once for each of the characters, like Aviators_Explorer:
a single mesh that follows the head. All the characters have their eyes at the same place, so a pair looks the same on everyone, but it
sits as near as the brows, the lids and the nose of each one allow in every expression, and its arms go around their own head.

Run headless from the repository root, after paint_glasses.py:
  blender -b --factory-startup -P ArtSource/Glasses/build_glasses.py -- [NAME ...] [--force] [--render FOLDER]

It never replaces a file that it already made unless --force says so, because they are meant to be edited by hand. A new character only
needs its name in CHARACTERS of ArtSource/Outfits/build_outfits.py.

Coordinates are Blender's, in meters: Z is up, they face -Y and their left is +X.
"""
import math
import os
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Outfits"), os.path.join(HERE, "..", "Things"), os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import build_outfits as clothes  # noqa: E402
import looks  # noqa: E402
import sheets  # noqa: E402
from shapes import Part  # noqa: E402

MATERIAL = "Autumn_Glasses"
EYE = Vector((.093, 1.467))         # across and up, the same for everyone: see body_template.py
NEAR = .0025                       # how near something of the face may get
EXPRESSIONS = ("Blink_L", "Blink_R", "MouthClosed", "Fear", "Calm")


def rounded(points, count):
    """A smooth closed line through some points, in steps of the same length."""
    fine, size = [], len(points)
    for i in range(size):
        a, b, c, d = (Vector(points[(i + k) % size]) for k in (-1, 0, 1, 2))
        for k in range(16):
            t = k / 16
            fine.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    lengths = [0.0]
    for a, b in zip(fine, fine[1:] + fine[:1]):
        lengths.append(lengths[-1] + (b - a).length)
    line, k = [], 0
    for i in range(count):
        far = lengths[-1] * i / count
        while lengths[k + 1] < far:
            k += 1
        line.append(fine[k].lerp(fine[(k + 1) % len(fine)], (far - lengths[k]) / (lengths[k + 1] - lengths[k])))
    return line


def circle(radius, count):
    return [Vector((math.cos(a), math.sin(a))) * radius for a in (2 * math.pi * k / count for k in range(count))]


def box(across, up, round_, count):
    """A rectangle with soft corners."""
    def power(x):
        return math.copysign(abs(x) ** (2 / round_), x)
    return [Vector((power(math.cos(a)) * across * (1 + .05 * math.sin(a)), power(math.sin(a)) * up)) for a in (2 * math.pi * (k + .5) / count for k in range(count))]


def heart(size, count):
    def point(t):
        return Vector((16 * math.sin(t) ** 3, 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t) + 2)) * size / 16
    return [point(-2 * math.pi * k / count) for k in range(count)]


class Kind:
    """One pair. Its outline is for the left eye, with the first number away from the nose."""

    def __init__(self, outline, wide, deep, frame, lens=None, bridge=(.016, .008), bars=1, hinge=.016, arm=(.0026, .0050), sides=6):
        self.outline, self.wide, self.deep, self.frame, self.lens = outline, wide, deep, frame, lens
        self.bridge, self.bars, self.hinge, self.arm, self.sides = bridge, bars, hinge, arm, sides


PAIRS = {
    # The ones that the Birdwatcher has worn for eleven years.
    "RoundGlasses": Kind(circle(.0625, 24), .0068, .0068, "tortoise", bridge=(.020, .012), arm=(.0026, .0058), sides=5),
    # Thin gold, and lenses that hide where somebody is looking.
    "Aviators": Kind(rounded([(-.050, .036), (-.020, .046), (.026, .047), (.058, .037), (.071, .010), (.067, -.028), (.044, -.060), (.010, -.070), (-.022, -.058),
                              (-.045, -.024), (-.056, .012)], 26), .0036, .0036, "goldWire", "lensGreen", bridge=(.018, .003), bars=2, hinge=.026, arm=(.0020, .0036), sides=5),
    # Thick and black, of somebody who reads the manual.
    "SquareGlasses": Kind(box(.0600, .0460, 5, 24), .0082, .0058, "frameBlack", bridge=(.014, .006), hinge=.026, arm=(.0032, .0072)),
    "CatEyeGlasses": Kind(rounded([(-.050, .022), (-.024, .035), (.014, .040), (.046, .050), (.067, .056), (.073, .044), (.066, .014), (.049, -.018), (.022, -.039), (-.012, -.042),
                                   (-.040, -.027), (-.054, -.002)], 28), .0068, .0055, "frameTeal", bridge=(.010, .007), hinge=.034, arm=(.0030, .0066)),
    "HeartGlasses": Kind(heart(.060, 26), .0066, .0056, "frameRed", "lensRed", bridge=(.012, .005), hinge=.022, arm=(.0028, .0060)),
}


class Face:
    """What the glasses have to leave room for."""

    def __init__(self, body):
        self.name, mesh = body.name, body.mesh.data
        keys = mesh.shape_keys.key_blocks
        rest = [v.co.copy() for v in mesh.vertices]
        moved = {i for name in EXPRESSIONS for i, one in enumerate(keys[name].data) if (one.co - rest[i]).length > .0005}
        eyes = body.group("Part_Eye_L", "Part_Eye_R")
        of_head = body.group("Part_Head", "Part_Jaw") | eyes
        face, hair, self.skin_points = set(), set(), []
        whole = max((one for one in clothes.islands(mesh) if one & moved), key=len)
        for piece in clothes.islands(mesh):
            if not piece <= of_head:
                continue
            low, top = ([f(rest[i][a] for i in piece) for a in range(3)] for f in (min, max))
            nose = low[0] < 0 < top[0] and top[0] - low[0] < .11 and low[1] < -.17 and top[2] < 1.50
            (face if piece & moved or piece & eyes or nose else hair).update(piece)

        def tree(which, places):
            return BVHTree.FromPolygons(places, [tuple(f.vertices) for f in mesh.polygons if all(i in which for i in f.vertices)])
        self.faces = [tree(face, [one.co for one in keys[name].data]) for name in ("Basis", *EXPRESSIONS)]
        self.skin, self.hair = tree(whole, rest), tree(hair, rest)

    def front(self, x, z):
        """How far the face comes out there in any expression."""
        hits = [tree.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0] for tree in self.faces]
        return min((hit.y for hit in hits if hit), default=1.0)

    def side(self, y, z, way, room):
        """How wide the head is there for something that needs `room`. It goes under the hair, but over hair so short that it would
        come through it."""
        def far(tree):
            hit = tree.ray_cast(Vector((way, y, z)), Vector((-way, 0, 0)))[0]
            return abs(hit.x) if hit and hit.x * way > 0 else 0
        skin, hair = far(self.skin), far(self.hair)
        return hair if skin < hair < skin + room + .003 else skin


class Maker:
    def __init__(self, name, face):
        self.kind, self.face, self.part = PAIRS[name], face, Part()
        # Every pair curves a little around the face.
        line = [Vector((side * (EYE.x + p.x + self.kind.wide * s), EYE.y + p.y)) for p in self.kind.outline for side in (1, -1) for s in (-1, 0, 1)]
        line += [Vector((EYE.x + p.x * t, EYE.y + p.y * t)) for p in self.kind.outline for t in (.3, .6, .85)] if self.kind.lens else []
        self.start = 0.0
        # A rim may press against the side of the nose, but a lens can't go into it.
        line = [p for p in line if self.kind.lens or abs(p.x) > .034]
        self.start = min(self.face.front(p.x, p.y) - self.depth(p.x) for p in line) - NEAR - self.kind.deep

    def depth(self, x):
        return self.start + .9 * x * x

    def place(self, x, z, out=0.0):
        """On the front of the glasses. `out` goes away from the face."""
        slope = 1.8 * x
        way = Vector((slope, -1, 0)).normalized()
        return Vector((x, self.depth(x), z)) + way * out

    def turn(self, rings, paint, closed):
        """A skin over rings of (point, normal)."""
        count, sides = len(rings), len(rings[0])
        made = []
        for i in range(count + closed):
            # The paint goes forth and back, so there is no seam.
            u = abs((i / (count - 1 + closed) * 2 + 1) % 2 - 1)
            made.append([(self.part.vertex(*rings[i % count][j % sides]), sheets.patch_uv(paint, u, j / sides)) for j in range(sides + 1)])
        for a, b in zip(made, made[1:]):
            for j in range(sides):
                ring = [a[j], a[j + 1], b[j + 1], b[j]]
                self.part.face([one[0] for one in ring], [one[1] for one in ring], MATERIAL)

    def rim(self, side):
        kind, line = self.kind, self.kind.outline
        rings = []
        for before, p, after in zip(line[-1:] + line[:-1], line, line[1:] + line[:1]):
            a, b = (p - before).normalized(), (after - p).normalized()
            way = (a + b).normalized()
            out = Vector((way.y, -way.x))
            out = out if out.dot(p) > 0 else -out
            # A sharp corner needs more.
            long = min(1 / max(way.dot(a), .6), 1.5)
            ring = []
            for k in range(kind.sides):
                angle = 2 * math.pi * (k + .5) / kind.sides
                c, s = math.cos(angle), math.sin(angle)
                flat = p + out * c * kind.wide * long
                at = self.place(side * (EYE.x + flat.x), EYE.y + flat.y, s * kind.deep)
                front = self.place(side * (EYE.x + flat.x), EYE.y + flat.y, 1) - self.place(side * (EYE.x + flat.x), EYE.y + flat.y)
                ring.append((at, Vector((side * out.x, 0, out.y)) * c + front * s))
            rings.append(ring)
        self.turn(rings, kind.frame, True)

    def lens(self, side):
        """From both sides, a little round."""
        for way in (1, -1):
            def point(p, t):
                x, z = side * (EYE.x + p.x * t), EYE.y + p.y * t
                at = self.place(x, z, .0035 * (1 - t * t) + .0006 * way)
                normal = (self.place(x, z, 1) - self.place(x, z)) + Vector((side * p.x, 0, p.y)) * 5 * t
                # The light in it goes the same way in both.
                return self.part.vertex(at, normal * way), sheets.patch_uv(self.kind.lens, .5 + side * p.x * t / .15, .5 + p.y * t / .15)
            middle = point(Vector((0, 0)), 0)
            rings = [[point(p, t) for p in self.kind.outline] for t in ((.6, 1) if way > 0 else (1,))]
            for k in range(len(rings[0])):
                n = (k + 1) % len(rings[0])
                for ring in ([middle, rings[0][k], rings[0][n]], *([a[k], b[k], b[n], a[n]] for a, b in zip(rings, rings[1:]))):
                    self.part.face([one[0] for one in ring], [one[1] for one in ring], MATERIAL)

    def bar(self, points, wide, high, paint, up=Vector((0, 0, 1))):
        """A flat rod along some points."""
        rings = []
        for i, p in enumerate(points):
            way = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            across = way.cross(up).normalized()
            top = across.cross(way)
            rings.append([(p + across * c * wide * 1.25 + top * s * high * 1.25, across * c / wide + top * s / high)
                          for c, s in ((math.cos(a), math.sin(a)) for a in (2 * math.pi * (k + .5) / 4 for k in range(4)))])
        self.turn(rings, paint, False)
        for ring, way in ((rings[0], points[0] - points[1]), (rings[-1], points[-1] - points[-2])):
            self.part.face([self.part.vertex(at, way) for at, _ in ring], [sheets.patch_uv(paint, .1, (k + .5) / 4) for k in range(4)], MATERIAL)

    def bridge(self):
        """Over the nose, from one rim to the other."""
        kind = self.kind
        high, arch = kind.bridge
        for number in range(kind.bars):
            z = high + .020 * number
            # Where the rim is at that height, on the side of the nose.
            x = EYE.x + min((p for p in kind.outline if p.x < 0), key=lambda p: abs(p.y - z)).x
            line = []
            for t in (-1, -.5, 0, .5, 1):
                at = Vector((x * t, EYE.y + z + arch * (1 - t * t)))
                y = min(self.depth(at.x), self.face.front(at.x, at.y) - NEAR - kind.deep)
                line.append(Vector((at.x, y, at.y)))
            # Without a step where the nose begins.
            line[1].y = line[3].y = min(line[1].y, line[3].y, (line[0].y + line[2].y) / 2)
            self.bar(line, kind.deep * .9, kind.wide * .85, kind.frame)

    def arm(self, side):
        """Along the head to the ear, and down behind it."""
        kind = self.kind
        thick, high = kind.arm
        corner = max((p for p in kind.outline if abs(p.y - kind.hinge) < .014), key=lambda p: p.x)
        begin = self.place(side * (EYE.x + corner.x + kind.wide * .3), EYE.y + corner.y)
        hinge, ear = Vector((abs(begin.x) + .003, begin.y + .012, begin.z)), Vector((.150, .012, 1.487))
        line = [hinge.lerp(ear, k / 7) for k in range(8)] + [ear + Vector((0, .020, -.006)), ear + Vector((0, .038, -.026))]
        room = 2 * thick + .0015
        for p in line:
            need = max(self.face.side(p.y, p.z + more, side, room) for more in (-high, 0, high)) + thick + .0015
            p.x = need if p.y > -.06 else max(p.x, need)
        # It is stiff, so it gets wider and narrower little by little.
        wide = [max(q.x - .22 * abs(q.y - p.y) for q in line) for p in line]
        for p, x in zip(line, wide):
            p.x = side * x
        line[-1].x -= side * .004
        self.bar([begin, *line], thick, high, kind.frame)
        return max(wide)

    def make(self, name):
        wide = []
        for side in (1, -1):
            self.rim(side)
            if self.kind.lens:
                self.lens(side)
            wide.append(self.arm(side))
        self.bridge()
        print("FIT", name, self.face.name, "front %.4f, arms %.3f and %.3f" % (self.start, *wide))
        obj = self.part.build(name + "_" + self.face.name, looks.material)
        obj["made"] = "ArtSource/Glasses/build_glasses.py"
        return obj


def picture(folder, name, obj, body):
    """In front, from the side and scared."""
    for one in bpy.data.objects:
        one.hide_render = one.type == "MESH" and one not in (obj, body.mesh) or one.type in ("LIGHT", "CAMERA")
    looks.light(bpy.context.scene, 2.4, 1.1)
    looks.camera(bpy.context.scene, 460, 440)
    keys = body.mesh.data.shape_keys.key_blocks
    at = Vector((0, 0, 1.49))
    for number, (turn, high, face) in enumerate(((0, 0, "MouthClosed"), (38, 8, "Fear"), (90, 0, "Calm"), (-50, 35, "MouthClosed"))):
        for key in keys[1:]:
            key.value = key.name == face
        a, b = math.radians(turn), math.radians(high)
        looks.shoot(os.path.join(folder, f"{name}-{body.name}-{number}.png"), at + Vector((math.sin(a) * math.cos(b), -math.cos(a) * math.cos(b), math.sin(b))) * 3, at, 205)
    for key in keys[1:]:
        key.value = 0


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    folder = arguments[arguments.index("--render") + 1] if "--render" in arguments else None
    for name in [one for one in PAIRS if one in arguments] or PAIRS:
        path = os.path.join(clothes.FOLDER, name + ".blend")
        if folder is None and os.path.exists(path) and "--force" not in arguments:
            print("KEPT", path)
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.unit_settings.system = "METRIC"
        kept, shared = [], None
        for one in clothes.CHARACTERS:
            body, skeleton = clothes.character(one)
            obj = Maker(name, Face(body)).make(name)
            shared = shared or skeleton
            clothes.rig(obj, [{"Head": 1.0}] * len(obj.data.vertices), shared)
            print("MADE", obj.name, looks.triangles(obj), "triangles")
            if folder:
                picture(folder, name, obj, body)
            kept.append(obj)
            # Only the first one is in view when somebody opens the file, because they all are in the same place.
            obj.hide_set(len(kept) > 1)
        if folder:
            continue
        for one in list(bpy.data.objects):
            if one not in (*kept, shared):
                bpy.data.objects.remove(one)
        shared.name = "HumanSkeleton"
        looks.save(path)


main()
