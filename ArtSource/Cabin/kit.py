"""Puts together Bigfoot's home: crooked logs with axe-cut ends, thick boards, stones, cushions and pots, all in one mesh.

Coordinates are Unity's, in meters: x is right, y is up and z is forward. Everything has two kinds of paint: its place on a
texture, see sheets.py, and four numbers in each vertex. The first three darken or tint it, with the shade of the corners
where little light gets in, and the last one says how much Bigfoot has worn it. PaintedModel.shader uses them.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
from shapes import Part  # noqa: E402

WOOD, MOSS, THINGS, YOGURT, GLASS = "Autumn_Cabin", "Autumn_Moss", "Autumn_Furniture", "Autumn_Yogurt", "Autumn_Glass"
DOWN = Vector((0, -1, 0))


def clamp(x, low=0.0, high=1.0):
    return min(max(x, low), high)


def smooth(start, end, x):
    t = clamp((x - start) / (end - start))
    return t * t * (3 - 2 * t)


def to_blender(point):
    return Vector((-point[0], -point[2], point[1]))


def rough(*seed):
    """Noise between about -1 and 1."""
    a, b, c = (*seed, 0.0, 0.0)[:3]
    return noise.noise(Vector((a * 1.31 + 0.17, b * 1.77 + 0.41, c * 2.13 + 0.29))) * 1.6


def luck(*seed):
    """A number between 0 and 1 that is always the same for the same seed."""
    return math.sin(sum(one * k for one, k in zip(seed, (12.9898, 78.233, 37.719)))) * 43758.5453 % 1


class Kit:
    def __init__(self, fine=True):
        self.part = Part()
        self.paint = []
        self.fine = fine
        self.count = 0

    # ------------------------------------------------------------ one face

    def vertex(self, point, normal, tone=1.0):
        self.paint.append(tone if hasattr(tone, "__len__") else (tone, tone, tone))
        return self.part.vertex(to_blender(point), to_blender(normal))

    def face(self, corners, uvs, material=WOOD):
        self.part.face(list(corners), list(uvs), material)

    def flat(self, points, uvs, material=WOOD, tone=1.0, middle=None, rounder=0.0, out=None):
        """A face of its own. It looks away from middle, or in the direction of out."""
        points = [Vector(p) for p in points]
        normal = sum((a.cross(b) for a, b in zip(points, points[1:] + points[:1])), Vector())
        if normal.length < 1e-9:
            return
        normal.normalize()
        center = sum(points, Vector()) / len(points)
        if normal.dot(out if out is not None else center - Vector(middle)) < 0:
            normal = -normal
        ways = [normal if not rounder else normal.lerp((p - Vector(middle)).normalized(), rounder) for p in points]
        tones = tone if isinstance(tone, list) else [tone] * len(points)
        self.face([self.vertex(p, n, t) for p, n, t in zip(points, ways, tones)], uvs, material)

    def seed(self):
        self.count += 1
        return self.count

    # ------------------------------------------------------------ logs

    def log(self, a, b, r0=0.215, r1=None, row=None, start=None, back=None, seam=DOWN, bend=0.07, cut=(True, True), step=0.85, sides=None,
            tone=None):
        """A hewn log from a to b. seam is the side where its paint begins, so it belongs where nobody looks."""
        seed = self.seed()
        a, b, r1 = Vector(a), Vector(b), r1 or r0
        row = row or sheets.LOGS[seed % 2]
        start = luck(seed, 1) * sheets.METERS if start is None else start
        back = luck(seed, 2) > .5 if back is None else back
        tone = tone or 0.90 + 0.20 * luck(seed, 3)
        tint = (tone * (1 + .03 * rough(seed, 4)), tone, tone * (1 - .05 * rough(seed, 4)))
        sides = sides or (sheets.FACETS if self.fine else 5)
        length = (b - a).length
        count = max(round(length / (step if self.fine else 3.5)), 1)
        way = (b - a).normalized()
        high = (seam - way * seam.dot(way)).normalized()
        side = way.cross(high)
        shape = [1 + .10 * rough(seed, k * 3.1) for k in range(sides)]

        def ring(t, size=1.0, slant=0.0):
            middle = a.lerp(b, t) + Vector([bend * rough(seed * 1.7, t * length * .42, axis * 9.1) for axis in range(3)]) * min(1, size)
            r = (r0 + (r1 - r0) * t) * size
            out = []
            for k in range(sides):
                angle = 2 * math.pi * (k + .16 * rough(seed, k * 5.3, 7)) / sides
                long = r * shape[k] * (1 + .055 * rough(seed * 2.3, k * 4.7, t * length * .8))
                out.append(middle + (high * math.cos(angle) + side * math.sin(angle)) * long + way * slant * math.cos(angle + seed))
            return middle, out

        chop = [min(.17 + .07 * rough(seed, end), length * .2) / length if cut[end] else 0 for end in (0, 1)]
        times = [chop[0] + (1 - chop[0] - chop[1]) * i / count for i in range(count + 1)]
        rings = [ring(t) for t in times]
        tall = row.height

        def uv(t, k):
            v = tall * k / sides
            return row.uv(start + (-t if back else t) * length, tall - v if back else v)

        # The flat sides have hard edges between them, but the light must not change in steps along the log.
        rounder = .30 if self.fine else .7
        for k in range(sides):
            n = (k + 1) % sides
            looks = []
            for (low, first), (top, second) in zip(rings, rings[1:]):
                normal = (first[n] - first[k]).cross(second[k] - first[k]).normalized()
                looks.append(normal if normal.dot((first[k] + first[n]) / 2 - low) > 0 else -normal)
            made = []
            for i, (middle, edge) in enumerate(rings):
                normal = (looks[max(i - 1, 0)] + looks[min(i, len(looks) - 1)]).normalized()
                made.append([self.vertex(edge[j], normal.lerp((edge[j] - middle).normalized(), rounder), tint) for j in (k, n)])
            for i, (t, u) in enumerate(zip(times, times[1:])):
                self.face([*made[i], *made[i + 1][::-1]], [uv(t, k), uv(t, k + 1), uv(u, k + 1), uv(u, k)])
        for end in (0, 1):
            middle, edge = rings[-end]
            out = way if end else -way
            disc = int(luck(seed, end, 5) * sheets.CUTS)

            def at(angle, share):
                half = sheets.END.height / 2 * share
                return sheets.END.uv((disc + .5) * sheets.METERS / sheets.CUTS + half * math.cos(angle), sheets.END.height / 2 + half * math.sin(angle))

            turns = [2 * math.pi * k / sides for k in range(sides + 1)]
            if cut[end] and self.fine:
                # The axe came from all around, so the end is a short, uneven point.
                _, tip = ring(1.0 if end else 0.0, .56 + .10 * rough(seed, end, 2), .035)
                for k in range(sides):
                    n = (k + 1) % sides
                    self.flat([edge[k], edge[n], tip[n], tip[k]], [at(turns[k], .97), at(turns[k + 1], .97), at(turns[k + 1], .60), at(turns[k], .60)],
                              WOOD, tint, middle - out * .3)
                self.flat(tip, [at(turns[k], .60) for k in range(sides)], WOOD, tint, out=out)
            else:
                self.flat(edge, [at(turns[k], .85) for k in range(sides)], WOOD, tint, out=out)

    # ------------------------------------------------------------ boards

    def board(self, middles, across, up, wide, thick, row=None, start=None, back=None, uneven=0.014, bevel=0.016, tone=None, under=True,
              reshape=None, ends=(0.0, 0.0)):
        """A thick board along some points. Its best side looks up. reshape(corner, t, side, top) may move each corner, and
        ends cuts them at a slant, in meters."""
        seed = self.seed()
        middles = [Vector(p) for p in middles]
        across, up = Vector(across).normalized(), Vector(up).normalized()
        row = row or sheets.PLANKS[seed % 3]
        start = sheets.STARTS[int(luck(seed, 1) * 3)] if start is None else start
        back = luck(seed, 2) > .5 if back is None else back
        tone = tone or 0.90 + 0.20 * luck(seed, 3)
        tint = (tone * (1 + .03 * rough(seed, 4)), tone, tone * (1 - .05 * rough(seed, 4)))
        lengths = [0.0]
        for a, b in zip(middles, middles[1:]):
            lengths.append(lengths[-1] + (b - a).length)
        total = lengths[-1]
        rings = []
        for i, middle in enumerate(middles):
            t = lengths[i] / total
            way = (middles[min(i + 1, len(middles) - 1)] - middles[max(i - 1, 0)]).normalized()
            high = (up - way * up.dot(way)).normalized()
            corners = []
            for side, top in ((-1, 1), (1, 1), (1, -1), (-1, -1)):
                half = wide / 2 + uneven * rough(seed * 1.9, lengths[i] * 1.6, side * 5)
                p = middle + across * side * half + high * top * (thick / 2 + .3 * uneven * rough(seed, lengths[i] * 2.2, side * 3))
                if i in (0, len(middles) - 1):
                    p += way * side * ends[0 if i == 0 else 1]
                corners.append(reshape(p, t, side, top) if reshape else p)
            rings.append((middle, corners, way))
        face, low = row.height - 2 * .018, .018

        def uv(k, i, share):
            s = start + (total - lengths[i] if back else lengths[i])
            if k % 2:
                return sheets.EDGE.uv(s + 1.3 * k, .004 + .07 * share)
            return row.uv(s, low + face * share)

        sides = [k for k in range(4) if under or k != 2]
        if not self.fine:
            for i in range(len(rings) - 1):
                (m, a, _), (n, b, _) = rings[i], rings[i + 1]
                for k in sides:
                    after = (k + 1) % 4
                    self.flat([a[k], a[after], b[after], b[k]], [uv(k, i, 0), uv(k, i, 1), uv(k, i + 1, 1), uv(k, i + 1, 0)], WOOD, tint, (m + n) / 2)
        else:
            made = []
            for middle, c, way in rings:
                ring = []
                for k in range(4):
                    a, b = c[k], c[(k + 1) % 4]
                    line = (b - a).normalized() * min(bevel, (b - a).length * .3)
                    normal = (b - a).cross(way)
                    if normal.dot((a + b) / 2 - middle) < 0:
                        normal = -normal
                    ring += [self.vertex(a + line, normal, tint), self.vertex(b - line, normal, tint)]
                made.append(ring)
            for i in range(len(made) - 1):
                a, b = made[i], made[i + 1]
                for k in range(4):
                    if k in sides:
                        self.face([a[2 * k], a[2 * k + 1], b[2 * k + 1], b[2 * k]], [uv(k, i, 0), uv(k, i, 1), uv(k, i + 1, 1), uv(k, i + 1, 0)])
                    after = 2 * ((k + 1) % 4)
                    # The round edge takes the light, worn border of the wide side.
                    share, more = ((1, 1 + .018 / face) if k % 2 == 0 else (-.018 / face, 0))
                    from_wide = k if k % 2 == 0 else (k + 1) % 4
                    if under or 2 not in (k, (k + 1) % 4):
                        self.face([a[2 * k + 1], a[after], b[after], b[2 * k + 1]],
                                  [uv(from_wide, i, share), uv(from_wide, i, more), uv(from_wide, i + 1, more), uv(from_wide, i + 1, share)])
        for end in (0, -1):
            middle, c, way = rings[end]
            # A clean cut, lighter than the sides. The rings of a whole log would be too much on something so thin.
            at = luck(seed, end, 6) * sheets.METERS
            place = [sheets.EDGE.uv(at + x * wide, .01 + .06 * y) for x, y in ((0, 1), (1, 1), (1, 0), (0, 0))]
            self.flat(c, place, WOOD, tuple(one * 1.3 for one in tint), out=way if end else -way)

    # ------------------------------------------------------------ stones and moss

    def stone(self, center, size, seed, uneven=0.16, hide=(), turn=0.0, clay=False):
        """A rough block. hide has the directions where nobody sees it, like (0, -1, 0)."""
        center, half = Vector(center), Vector(size) / 2
        spin = Matrix.Rotation(turn, 3, "Y")
        corners = {}
        for x in (-1, 1):
            for y in (-1, 1):
                for z in (-1, 1):
                    push = [1 - uneven * (.45 + .55 * rough(seed * 3.3 + x, y * 2.2 + axis * 5, z * 2.7)) for axis in range(3)]
                    corners[x, y, z] = Vector((x * half.x * push[0], y * half.y * push[1], z * half.z * push[2]))
        tone = .80 + .36 * luck(seed, 1)
        # Some are gray and some are the brown of the stones on the path.
        warm = .20 * luck(seed, 5)
        tint = (tone * (1.02 + warm * .4), tone * (1 - warm * .3), tone * (.98 - warm))
        light = tuple(min(one * 1.16, 1.3) for one in tint)
        place = (luck(seed, 3) * sheets.METERS, .03 + luck(seed, 4) * .10)
        soft = min(half) * .34 if self.fine else 0
        inset = {}
        for axis in range(3):
            for sign in (-1, 1):
                out = Vector([sign if i == axis else 0 for i in range(3)])
                if any((Vector(h) - out).length < .1 for h in hide):
                    continue
                u, v = [i for i in range(3) if i != axis]
                keys = []
                for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    key = [0, 0, 0]
                    key[axis], key[u], key[v] = sign, p, q
                    keys.append(tuple(key))
                middle = sum((corners[k] for k in keys), Vector()) / 4
                points = [corners[k] + (middle - corners[k]).normalized() * soft * (1.2 + .5 * rough(seed, axis * sign, sum(k) + k[0] * 3)) for k in keys]
                for k, p in zip(keys, points):
                    inset[axis, k] = p
                self.flat([center + spin @ p for p in points], [self.on_stone(p, u, v, place, axis) for p in points], WOOD, tint, center, .22)
        if not self.fine:
            return
        for axis in range(3):
            u, v = [i for i in range(3) if i != axis]
            for p in (-1, 1):
                for q in (-1, 1):
                    ends = []
                    for sign in (-1, 1):
                        key = [0, 0, 0]
                        key[axis], key[u], key[v] = sign, p, q
                        ends.append(tuple(key))
                    ring = [(u, ends[0]), (u, ends[1]), (v, ends[1]), (v, ends[0])]
                    if all(one in inset for one in ring):
                        self.flat([center + spin @ inset[one] for one in ring], [self.on_stone(inset[one], axis, u, place, v) for one in ring],
                                  WOOD, light, center, .4)
        for key in corners:
            ring = [(axis, key) for axis in range(3)]
            if all(one in inset for one in ring):
                self.flat([center + spin @ inset[one] for one in ring], [self.on_stone(inset[one], 0, 1, place, 2) for one in ring], WOOD, light, center, .4)

    @staticmethod
    def on_stone(p, u, v, place, axis):
        return sheets.STONE.uv(place[0] + p[u] + axis * 1.9, clamp(place[1] + .24 + p[v] * .8, .01, .61))

    def moss(self, surface, radii, seed, thick=0.05):
        """Many small tufts that grew into each other. surface(a, b) gives a point and the direction it looks to, with a and b
        in meters."""
        if not self.fine:
            self.tuft(surface, (0, 0), radii, seed, thick)
            return
        count = 9
        for i in range(count):
            # From the middle to the outside, smaller and smaller.
            far, angle = math.sqrt(i / count) * .92, i * 2.39996 + seed
            size = (.60 - .36 * far) * (1 + .25 * rough(seed, i * 3.7))
            at = (radii[0] * far * math.cos(angle), radii[1] * far * math.sin(angle))
            self.tuft(surface, at, (radii[0] * size, radii[1] * size), seed + i * 1.7, thick * (1.15 - .55 * far))

    def tuft(self, surface, at, radii, seed, thick):
        around = 11 if self.fine else 7
        rings = [(0, 1.0), (.62, .80), (1.0, -.45)] if self.fine else [(0, 1.0), (1.0, -.3)]
        made = []
        for share, high in rings:
            ring = []
            for k in range(around if share else 1):
                angle = 2 * math.pi * k / around
                long = share * (1 + .22 * rough(seed, math.cos(angle) * 1.7, math.sin(angle) * 1.7) + .24 * rough(seed, k * 3.3))
                a, b = at[0] + radii[0] * long * math.cos(angle), at[1] + radii[1] * long * math.sin(angle)
                point, normal = surface(a, b)
                bump = 1 + .4 * rough(seed * 2, a * 6, b * 6)
                lean = (surface(a + .02 * math.cos(angle), b + .02 * math.sin(angle))[0] - point).normalized()
                tone = .98 - .34 * share + .10 * rough(seed, 3)
                tone = (tone * .96, tone, tone * .80)
                ring.append((self.vertex(point + normal * thick * high * bump, normal + lean * share * 1.1, tone), (a / 1.5 + seed * .37, b / 1.5)))
            made.append(ring)
        for inner, outer in zip(made, made[1:]):
            for k in range(around):
                n = (k + 1) % around
                ring = [inner[0], outer[k], outer[n]] if len(inner) == 1 else [inner[k], outer[k], outer[n], inner[n]]
                self.face([one[0] for one in ring], [one[1] for one in ring], MOSS)

    # ------------------------------------------------------------ round things

    def lathe(self, profile, place=Vector(), axis=Vector((0, 1, 0)), sides=16, paint=("metal", 0, 1, 0, 1), material=None, sharp=40, wave=0.0,
              tone=1.0):
        """Turns an outline of radius and height around an axis. paint says which part of a texture it takes."""
        material = material or sheets.owner(paint[0])
        axis = Vector(axis).normalized()
        turn = Vector((0, 1, 0)).rotation_difference(axis).to_matrix()
        lengths = [0.0]
        for (r, y), (p, q) in zip(profile, profile[1:]):
            lengths.append(lengths[-1] + math.hypot(p - r, q - y))
        name, u0, u1, v0, v1 = paint
        steps = [Vector((q - y, r - p)).normalized() for (r, y), (p, q) in zip(profile, profile[1:])]
        for i in range(len(profile) - 1):
            rows = []
            for end in (i, i + 1):
                r, y = profile[end]
                near = steps[end - 1] if end == i else (steps[end] if end < len(steps) else None)
                near = None if end == 0 else near
                flat = steps[i]
                if near is not None and near.dot(flat) > math.cos(math.radians(sharp)):
                    flat = (flat + near).normalized()
                ring = []
                for j in range(sides + 1):
                    angle = 2 * math.pi * (j % sides) / sides
                    c, d = math.cos(angle), math.sin(angle)
                    wide = r * (1 + wave * rough(c * 1.9, d * 1.9, y * 3))
                    ring.append((self.vertex(place + turn @ Vector((wide * c, y, wide * d)), turn @ Vector((flat.x * c, flat.y, flat.x * d)), tone),
                                 (j / sides, lengths[end] / lengths[-1]) if material == GLASS else
                                 self.on(name, u0 + (u1 - u0) * j / sides, v0 + (v1 - v0) * lengths[end] / lengths[-1])))
                rows.append(ring)
            for j in range(sides):
                ring = [rows[0][j], rows[0][j + 1], rows[1][j + 1], rows[1][j]]
                if profile[i][0] < 1e-4:
                    ring = ring[1:]
                elif profile[i + 1][0] < 1e-4:
                    ring = ring[:3]
                self.face([one[0] for one in ring], [one[1] for one in ring], material)

    @staticmethod
    def on(name, u, v):
        """A place on a patch of the furniture's texture, or on a row of the cabin's: ("log", start, height)."""
        if isinstance(name, str):
            return sheets.patch_uv(name, clamp(u), clamp(v))
        return name.uv(u, v)

    def tube(self, points, radius, paint=("metal", 0, 1, .2, .8), material=None, sides=8, tone=1.0):
        """A smooth pipe. radius may change along it."""
        material = material or sheets.owner(paint[0])
        points = [Vector(p) for p in points]
        radii = radius if hasattr(radius, "__len__") else [radius] * len(points)
        name, u0, u1, v0, v1 = paint
        high, rings = None, []
        for i, point in enumerate(points):
            way = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            high = (high or Vector((.13, 1, .21))) if abs(way.y) < .95 or high else Vector((1, .1, .2))
            high = (high - way * high.dot(way)).normalized()
            side, ring = way.cross(high), []
            for j in range(sides + 1):
                angle = 2 * math.pi * (j % sides) / sides
                out = high * math.cos(angle) + side * math.sin(angle)
                t = i / (len(points) - 1)
                ring.append((self.vertex(point + out * radii[i], out, tone), self.on(name, u0 + (u1 - u0) * t, v0 + (v1 - v0) * j / sides), point))
            rings.append((ring, way))
        for (a, _), (b, _) in zip(rings, rings[1:]):
            for j in range(sides):
                ring = [a[j], a[j + 1], b[j + 1], b[j]]
                self.face([one[0] for one in ring], [one[1] for one in ring], material)
        for (ring, way), sign, at in ((rings[0], -1, 0), (rings[-1], 1, -1)):
            if radii[at] > .004:
                points_ = [self.part.points[one[0]] for one in ring[:-1]]
                corners = []
                for p in points_:
                    self.paint.append((tone, tone, tone))
                    corners.append(self.part.vertex(p, to_blender(way * sign)))
                self.face(corners, [one[1] for one in ring[:-1]], material)

    def pillow(self, center, half, paint, round_=3.2, turn=None, dent=None, across=18, rows=10, material=None, tone=1.0, along=None):
        """A cushion, or anything else between a ball (2) and a box (8). dent(point) moves its points, before it is turned. With
        along, 0 for x or 2 for z, the ribs of its cloth run around it like around a roll that lies in that direction."""
        material = material or sheets.owner(paint[0])
        center, half, turn = Vector(center), Vector(half), turn or Matrix.Identity(3)
        name, u0, u1, v0, v1 = paint
        across, rows = across if self.fine else across // 2, rows if self.fine else rows // 2

        def power(x):
            return math.copysign(abs(x) ** (2 / round_), x)

        def point(a, b):
            flat, out, high = power(math.cos(b)) * power(math.cos(a)), power(math.cos(b)) * power(math.sin(a)), power(math.sin(b))
            if along == 0:
                flat, high, out = high, -out, -flat     # a starts behind, where nobody sees the seam
            elif along == 2:
                flat, high, out = out, -flat, high      # and here below
            p = Vector((half.x * flat, half.y * high, half.z * out))
            return dent(p) if dent and dented else p

        def look(a, b):
            e = .012
            return (point(a + e, b) - point(a - e, b)).cross(point(a, min(b + e, math.pi / 2)) - point(a, max(b - e, -math.pi / 2)))

        # Which way is out is the same all over the cushion, also on the sides of a deep dent. So ask before it has any.
        dented = False
        outwards = 1 if look(.8, .5).dot(point(.8, .5)) > 0 else -1
        dented = True
        made = []
        for i in range(rows + 1):
            b = -math.pi / 2 + math.pi * i / rows
            ring = []
            for j in range(across + 1):
                a = 2 * math.pi * ((j % across) + .5) / across
                p, normal = point(a, b), look(a, b) * outwards
                if normal.length < 1e-12:
                    normal = p.copy()
                u, v = j / across, i / rows
                if along is not None:
                    u, v = (power(math.sin(b)) + 1) / 2, u
                ring.append((self.vertex(center + turn @ p, turn @ normal, tone), self.on(name, u0 + (u1 - u0) * u, v0 + (v1 - v0) * v)))
            made.append(ring)
        for i in range(rows):
            for j in range(across):
                ring = [made[i][j], made[i][j + 1], made[i + 1][j + 1], made[i + 1][j]]
                if i == 0:
                    ring = [made[0][j], made[1][j + 1], made[1][j]]
                elif i == rows - 1:
                    ring = ring[:3]
                self.face([one[0] for one in ring], [one[1] for one in ring], material)

    def drop(self, center, radii, seed, high, arms=0.35, up=Vector((0, 1, 0)), front=Vector((0, 0, 1))):
        """A splash of yogurt on a flat place."""
        up, front = Vector(up).normalized(), Vector(front)
        side = up.cross(front).normalized()
        count, made = 18, []
        for share, tall, lean in ((0, 1, 0), (.55, .92, .15), (.86, .60, .8), (1.0, -.05, 1.6)):
            ring = []
            for k in range(count if share else 1):
                angle = 2 * math.pi * k / count
                long = share * (1 + arms * rough(seed, math.cos(angle) * 2.4, math.sin(angle) * 2.4))
                out = side * math.cos(angle) * radii[0] * long + front * math.sin(angle) * radii[1] * long
                ring.append(self.vertex(Vector(center) + out + up * high * tall, up + (out.normalized() if share else Vector()) * lean))
            made.append(ring)
        for inner, outer in zip(made, made[1:]):
            for k in range(count):
                n = (k + 1) % count
                self.face([inner[0], outer[k], outer[n]] if len(inner) == 1 else [inner[k], outer[k], outer[n], inner[n]], [(0, 0)] * (3 if len(inner) == 1 else 4),
                          YOGURT)

    # ------------------------------------------------------------ shade, and the end

    def triangles(self):
        return self.part.triangles()

    def finish(self, name, material, wear=None, far=1.6, darkest=0.36, floor=True):
        """Bakes the shade into the vertices and makes the object. wear(point, normal) says how much each place is worn."""
        points, normals = self.part.points, self.part.normals
        solid = [f for f, m in zip(self.part.faces, self.part.materials) if m != GLASS]
        corners = list(points)
        if floor:
            count = len(corners)
            corners += [Vector((x, y, -.02)) for x, y in ((-30, -30), (30, -30), (30, 30), (-30, 30))]
            solid.append(tuple(range(count, count + 4)))
        tree = BVHTree.FromPolygons(corners, solid)
        rays = []
        for i in range(40):
            high, angle = math.sqrt(1 - (i + .5) / 40), i * 2.39996
            flat = math.sqrt(1 - high * high)
            rays.append((flat * math.cos(angle), flat * math.sin(angle), high))
        colors, known = [], {}
        for index, (p, n, tint) in enumerate(zip(points, normals, self.paint)):
            key = (*(round(c, 3) for c in p), *(round(c, 1) for c in n))
            if key not in known:
                a = n.orthogonal().normalized()
                b = n.cross(a)
                at, light = p + n * .012, 0.0
                for x, y, z in rays:
                    hit = tree.ray_cast(at, a * x + b * y + n * z, far)[3]
                    light += 1 if hit is None else min(hit / far, 1) ** .6 * .8
                known[key] = light / len(rays)
            open_ = smooth(.0, .95, known[key])
            # Shade is a warm brown, like in the paint of the boat.
            shade = [low + (1 - low) * open_ for low in (darkest * 1.12, darkest * .98, darkest * .92)]
            worn = wear(Vector((-p.x, p.z, -p.y)), Vector((-n.x, n.z, -n.y))) if wear else 0.0
            colors.append([min(t * s / 1.35, 1) for t, s in zip(tint, shade)] + [clamp(worn)])
        obj = self.part.build(name, material)
        # Unity gets these numbers as they are written here: the exporter changes them from linear to sRGB on the way.
        paint = np.array(colors, np.float32)
        paint[:, :3] = np.where(paint[:, :3] <= .04045, paint[:, :3] / 12.92, ((paint[:, :3] + .055) / 1.055) ** 2.4)
        layer = obj.data.color_attributes.new("Paint", "FLOAT_COLOR", "POINT")
        layer.data.foreach_set("color", paint.ravel())
        return obj
