"""The shape of Bigfoot's rowing boat: thick planks, a seat that sags under him, his yogurt, and fur caught on the wood.

Coordinates are Blender's, in meters: the bow looks to -Y and z is up. Every timber is flat with round edges, like the trees.
Each one also has its own strip of the texture, measured in meters, which paint_boat.py paints. build() is used by both.
"""
import math

import numpy as np
from mathutils import Matrix, Vector, noise

from shapes import Part

SIZE = 2048
PAD = 6
WOOD, YOGURT = "Autumn_Boat", "Autumn_Yogurt"
MIDDLE = 0.25           # where it is widest
THICK = 0.055           # of the planks of the sides
FLOOR = 0.20            # height of the floor inside
RIBS = (-1.25, -0.52, 0.74, 1.22)
SEAT = (0.16, 0.46)     # y and height of the seat he uses
SAG = 0.13
FEET = (0.66, -0.52)    # size compared with his real feet, and y of their middle


def clamp(x, low=0.0, high=1.0):
    return min(max(x, low), high)


# ---------------------------------------------------------------- texture strips

class Strip:
    """A rectangle of the texture. s goes along the timber and v around it, both in meters."""

    def __init__(self, kind, length, sides, seed, density=1.0, **more):
        self.kind, self.length, self.sides, self.seed, self.density = kind, length, sides, seed, density
        self.height = max(end for _, end in sides)
        self.more = more
        self.at, self.scale = (0, 0), 1.0

    def uv(self, s, v):
        return ((self.at[0] + s * self.scale) / SIZE, (self.at[1] + v * self.scale) / SIZE)


def pack(strips):
    """Gives each strip its place, as big as possible."""
    def place(scale):
        x, y, rows = 0, 0, []
        for strip in sorted(strips, key=lambda one: -one.height * one.density):
            wide = math.ceil(strip.length * scale * strip.density) + 2 * PAD
            tall = math.ceil(strip.height * scale * strip.density) + 2 * PAD
            if wide > SIZE:
                return False
            row = next((r for r in rows if r[0] + wide <= SIZE and tall <= r[2]), None)
            if row is None:
                if y + tall > SIZE:
                    return False
                row = [0, y, tall]
                rows.append(row)
                y += tall
            strip.at, strip.scale = (row[0] + PAD, row[1] + PAD), scale * strip.density
            row[0] += wide
        return True

    low, high = 20.0, 2000.0
    for _ in range(30):
        middle = (low + high) / 2
        low, high = (middle, high) if place(middle) else (low, middle)
    place(low)
    return low


# ---------------------------------------------------------------- timbers

class Boat:
    def __init__(self):
        self.part = Part()
        self.strips = []

    def strip(self, *args, **more):
        self.strips.append(Strip(*args, seed=len(self.strips) + 1, **more))
        return self.strips[-1]

    def face(self, corners, strip, places, material=WOOD):
        self.part.face(corners, [(strip, s, v) for s, v in places], material)

    def board(self, stations, kind, bevel=0.018, hide=(), density=1.0, **more):
        """A timber through sections of four corners. Side 0 is between the corners 0 and 1, the one that is seen most."""
        rows = np.array([[tuple(c) for c in one] for one in stations], float)
        along = np.gradient(rows, axis=0)
        along /= np.maximum(np.linalg.norm(along, axis=-1, keepdims=True), 1e-9)
        middles = rows.mean(1)
        lengths = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(middles, axis=0), axis=1))])
        rows[0] += along[0] * bevel
        rows[-1] -= along[-1] * bevel
        wide = [float(np.linalg.norm(rows[:, (k + 1) % 4] - rows[:, k], axis=1).mean()) for k in range(4)]
        sides, v = [], 0.0
        for k in range(4):
            if k in hide:
                sides.append((v, v))
                continue
            sides.append((v + bevel, v + max(wide[k] - bevel, bevel * 1.2)))
            v = sides[-1][1] + bevel * 0.4
        strip = self.strip(kind, float(lengths[-1]), sides, density=density, bevel=bevel, **more)

        rings = []
        for row, ways, center in zip(rows, along, middles):
            ring = []
            for k in range(4):
                a, b = Vector(row[k]), Vector(row[(k + 1) % 4])
                edge = b - a
                step = edge.normalized() * min(bevel, edge.length * 0.4)
                normal = edge.cross(Vector(ways[k] + ways[(k + 1) % 4]))
                if normal.dot((a + b) / 2 - Vector(center)) < 0:
                    normal = -normal
                ring += [self.part.vertex(a + step, normal), self.part.vertex(b - step, normal)]
            rings.append(ring)
        for i in range(len(rings) - 1):
            a, b, s, t = rings[i], rings[i + 1], lengths[i], lengths[i + 1]
            for k in range(4):
                if k not in hide:
                    low, high = sides[k]
                    self.face([a[2 * k], a[2 * k + 1], b[2 * k + 1], b[2 * k]], strip, [(s, low), (s, high), (t, high), (t, low)])
                after = (k + 1) % 4
                if k in hide and after in hide:
                    continue
                # The round edge between two sides takes the paint next to it.
                low, high = (sides[k][1], sides[k][1] + bevel) if k not in hide else (sides[after][0] - bevel, sides[after][0])
                p, q = 2 * k + 1, 2 * after
                self.face([a[p], a[q], b[q], b[p]], strip, [(s, low), (s, high), (t, high), (t, low)])
        for end, sign in ((0, -1), (-1, 1)):
            self.cap(stations[end], rings[end], Vector(along[end].mean(0)) * sign, strip, lengths[end], sides, bevel, density, hide)
        return strip, lengths

    def cap(self, section, ring, out, strip, s, sides, bevel, density, hide):
        section = [Vector(c) for c in section]
        inset = []
        for k in range(4):
            before, after = section[k - 1] - section[k], section[(k + 1) % 4] - section[k]
            move = before.normalized() * min(bevel, before.length * 0.4) + after.normalized() * min(bevel, after.length * 0.4)
            inset.append(section[k] + move)
        corners = [self.part.vertex(p, out) for p in inset]
        across, up = (inset[1] - inset[0]).length, (inset[2] - inset[1]).length
        end = self.strip("end", max(across, 0.01), [(0, max(up, 0.01))], density=density)
        self.face(corners, end, [(0, 0), (across, 0), (across, up), (0, up)])
        for k in range(4):
            low, high = sides[k]
            after = (k + 1) % 4
            if k not in hide:
                self.face([ring[2 * k], ring[2 * k + 1], corners[after], corners[k]], strip, [(s, low), (s, high), (s, high), (s, low)])
            self.face([ring[2 * k + 1], ring[2 * after], corners[after]], strip, [(s, high), (s, high + bevel * 0.3), (s, high)])

    def rod(self, points, radii, kind, sides=8, flat=Vector((0, 0, 1)), material=WOOD, density=1.0, close=(True, True), **more):
        """A round timber. radii has two for each point: sideways, and in the direction of flat."""
        points = [Vector(p) for p in points]
        radii = [r if hasattr(r, "__len__") else (r, r) for r in radii]
        if close[0]:
            points = [points[0], *points]
            radii = [tuple(r * 0.62 for r in radii[0]), *radii]
            points[1] = points[0] + (points[2] - points[0]).normalized() * min(radii[1]) * 0.45
        if close[1]:
            points = [*points, points[-1]]
            radii = [*radii, tuple(r * 0.62 for r in radii[-1])]
            points[-2] = points[-1] + (points[-3] - points[-1]).normalized() * min(radii[-2]) * 0.45
        lengths = [0.0]
        for a, b in zip(points, points[1:]):
            lengths.append(lengths[-1] + (b - a).length)
        around = 2 * math.pi * max((a + b) / 2 for a, b in radii)
        strip = self.strip(kind, lengths[-1], [(0, around)], density=density, bevel=0, **more)
        rings = []
        for i, (point, (a, b)) in enumerate(zip(points, radii)):
            way = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            high = (flat - way * flat.dot(way)).normalized()
            side = way.cross(high)
            before, after = radii[max(i - 1, 0)], radii[min(i + 1, len(radii) - 1)]
            run = max(lengths[min(i + 1, len(points) - 1)] - lengths[max(i - 1, 0)], 1e-3)
            lean = clamp((before[0] + before[1] - after[0] - after[1]) / 2 / run, -1.5, 1.5)
            ring = []
            for j in range(sides):
                angle = 2 * math.pi * (j + 0.5) / sides
                c, d = math.cos(angle), math.sin(angle)
                # Square enough for the blade of an oar to have two flat sides.
                ring.append(self.part.vertex(point + side * c * a + high * d * b, side * c / a * b + high * d + way * lean))
            rings.append(ring)
        for i in range(len(rings) - 1):
            for j in range(sides):
                k = (j + 1) % sides
                low, high = around * j / sides, around * (j + 1) / sides
                s, t = lengths[i], lengths[i + 1]
                self.face([rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]], strip, [(s, low), (s, high), (t, high), (t, low)], material)
        for ring, sign, wanted in ((rings[0], -1, close[0]), (rings[-1], 1, close[1])):
            if wanted:
                out = (points[-1] - points[-2] if sign > 0 else points[0] - points[1]).normalized()
                corners = [self.part.vertex(self.part.points[i], out) for i in ring]
                size = 2 * max(radii[0 if sign < 0 else -1])
                end = self.strip("end", size, [(0, size)], density=density) if material == WOOD else strip
                self.face(corners, end, [(size / 2 * (1 + math.cos(2 * math.pi * (j + .5) / sides)), size / 2 * (1 + math.sin(2 * math.pi * (j + .5) / sides)))
                                         for j in range(sides)], material)
        return strip

    def lathe(self, place, profile, kind, sides=14, material=WOOD, swirl=0.0, density=1.0):
        """Turns an outline of radius and height around an axis. place is a matrix."""
        lengths, count = [0.0], len(profile)
        flats = []
        for (r, z), (p, q) in zip(profile, profile[1:]):
            long = math.hypot(p - r, q - z)
            lengths.append(lengths[-1] + long)
            # Each corner looks where its longest neighbor looks, so short steps become round edges.
            flats.append(Vector((q - z, r - p)) * long)
        around = 2 * math.pi * max(r for r, _ in profile)
        strip = self.strip(kind, lengths[-1], [(0, around)], density=density, bevel=0) if material == WOOD else None
        turn = place.to_3x3()
        rings = []
        for i, (r, z) in enumerate(profile):
            flat = sum((flats[k] for k in (i - 1, i) if 0 <= k < count - 1), Vector((0, 0)))
            ring = []
            for j in range(sides):
                angle = 2 * math.pi * j / sides
                wave = 1 + swirl * math.sin(angle + z * 26) * (0 < i < count - 1)
                c, d = math.cos(angle), math.sin(angle)
                ring.append(self.part.vertex(place @ Vector((r * c * wave, r * d * wave, z)), turn @ Vector((flat.x * c, flat.x * d, flat.y))))
            rings.append(ring)
        for i in range(count - 1):
            for j in range(sides):
                k = (j + 1) % sides
                low, high = around * j / sides, around * (j + 1) / sides
                self.face([rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]], strip,
                          [(lengths[i], low), (lengths[i], high), (lengths[i + 1], high), (lengths[i + 1], low)], material)

    def lock(self, strip, root, way, up, length, width, droop):
        """A pointed lock of fur, like the ones of Bigfoot."""
        way, side = way.normalized(), way.cross(up).normalized()
        up = side.cross(way)
        rows, rings = 5, []
        for row in range(rows + 1):
            t = row / rows
            wide = float(np.interp(t, [0, .14, .32, .55, .78, 1], [.62, .92, 1, .8, .46, .03])) * width / 2
            spot = root + way * length * t + up * length * 0.10 * math.sin(math.pi * t) + Vector((0, 0, -1)) * droop * length * t * t
            ring = [(spot - side * wide, -side + up * .5, 0.0), (spot + up * wide * .55, up, 0.5), (spot + side * wide, side + up * .5, 1.0),
                    (spot - up * wide * .45, -up, 0.5)]
            rings.append([(self.part.vertex(p, n), t, 0.5 + (v - 0.5) * wide * 2 / width) for p, n, v in ring])
        for a, b in zip(rings, rings[1:]):
            for i in range(4):
                j = (i + 1) % 4
                ring = [a[i], a[j], b[j], b[i]]
                self.face([one[0] for one in ring], strip, [(one[1] * strip.length, one[2] * strip.height) for one in ring])


# ---------------------------------------------------------------- hull

def keel(y):
    """Height of the bottom, which rises at both ends."""
    return 0.15 * clamp((-y - 0.5) / 1.5) ** 2 + 0.04 * clamp((y - 0.6) / 1.2) ** 2


def sheer(y):
    """Height of the rim."""
    return 0.76 + 0.32 * clamp(-y / 2.3, 0, 1.2) ** 2 + 0.09 * clamp(y / 1.9) ** 2


def hull(u, t):
    """A point of the left side. u goes from the floor (0) to the rim (1), t from the stern (-1) to the bow (1)."""
    wide = 0.60 + 0.43 * math.sin(clamp(u, 0, 1) * math.pi / 2) ** 0.8 + 0.1 * min(u, 0)
    if t >= 0:
        angle = t * math.pi / 2
        x = 0.045 + (wide - 0.045) * max(math.cos(angle), 0) ** 0.75
        y = MIDDLE + (-(1.95 + 0.40 * u) - MIDDLE) * math.sin(angle)
    else:
        x, y = wide * (1 - 0.20 * t * t), MIDDLE + (1.75 + 0.20 * u - MIDDLE) * -t
    return Vector((x, y, keel(y) + (sheer(y) - keel(y)) * u))


def outwards(u, t):
    e = 0.01
    along = hull(u, min(t + e, 0.995)) - hull(u, max(min(t, 0.985) - e, -1))
    up = hull(u + e, t) - hull(u - e, t)
    out = along.cross(up).normalized()
    return out if out.x > 0 else -out


MANY = [i / 100 for i in range(-100, 101)]


def half(u, y):
    """Half the width at a height u and a place y."""
    line = sorted((p.y, p.x) for p in (hull(u, t) for t in MANY))
    return float(np.interp(y, [p[0] for p in line], [p[1] for p in line]))


def inside(y, z):
    """Half of the free width between the planks."""
    return max(half(clamp((z - keel(y)) / (sheer(y) - keel(y))), y) - THICK + 0.005, 0.02)


def flip(point, side):
    return Vector((point.x * side, point.y, point.z))


def wobble(a, b, c=0.37):
    return noise.noise(Vector((a, b, c)))


STATIONS = [-1, -.68, -.34, 0, .20, .37, .52, .66, .78, .89, 1]


def add_hull(boat):
    levels = [0, .29, .54, .78, .985]
    for side in (-1, 1):
        for number, (low, high) in enumerate(zip(levels, levels[1:])):
            sections = []
            for t in STATIONS:
                thin = 1 - 0.55 * clamp((t - 0.7) / 0.3)
                seed = (t * 2.1, number * 3.7, side * 5.3)
                # The lower edge stands out over the plank below, so every plank casts its own shade.
                a, b = outwards(low, t), outwards(high, t)
                bottom = hull(low - 0.025, t) + a * (0.036 + 0.008 * wobble(*seed)) + Vector((0, 0, 0.012 * wobble(seed[1], *seed[:2])))
                top = hull(high, t) + b * 0.004
                section = [bottom, top, top - b * THICK * thin, bottom - a * THICK * thin]
                sections.append([flip(Vector((max(p.x, 0.012), p.y, p.z)), side) for p in section])
            strip, lengths = boat.board(sections, "plank", 0.016, outer=True, tone=(0.0, 0.5, -0.4, 0.2)[number] + 0.25 * side * (-1) ** number)
            ys = [hull(low, t).y for t in STATIONS][::-1]
            strip.more["nails"] = [(float(np.interp(y, ys, lengths[::-1])), 0, 0.80) for y in RIBS]
        rim = []
        for t in STATIONS:
            point, out = hull(1, t), outwards(1, t)
            out = Vector((out.x, out.y, 0)).normalized()
            thin = 1 - 0.35 * clamp((t - 0.7) / 0.3)
            lift = Vector((0, 0, 0.010 * wobble(t * 3.1, side * 2.2)))
            if t == -1:
                point = point + Vector((0, 0.05, 0))
            rim.append([flip(point + out * a * thin + lift + Vector((0, 0, b)), side) for a, b in ((.062, -.045), (.062, .047), (-.080, .047), (-.080, -.045))])
        boat.board(rim, "timber", 0.022, tone=0.15)
        for y in RIBS:
            sections = []
            for u in (.13, .30, .47, .63, .79, .93):
                z = keel(y) + (sheer(y) - keel(y)) * u
                front, back = inside(y - .05, z), inside(y + .05, z)
                section = [(front - .062, y - .046, z), (back - .062, y + .046, z), (back + .012, y + .046, z), (front + .012, y - .046, z)]
                sections.append([flip(Vector(p), side) for p in section])
            boat.board(sections, "timber", 0.016, hide=(2,), tone=-0.35)

    # The bottom, seen between the boards of the floor.
    ys = [1.76, 1.0, .2, -.5, -1.0, -1.4, -1.7, -1.9]
    boat.board([[(-half(0, y), y, keel(y) + .05), (half(0, y), y, keel(y) + .05), (half(0, y), y, keel(y)), (-half(0, y), y, keel(y))] for y in ys],
               "timber", 0.012, density=0.15, tone=-0.8)
    # The stern, and the post of the bow that goes on as the keel.
    levels = [0, .36, .70, 1.0]
    for number, (low, high) in enumerate(zip(levels, levels[1:])):
        sections = []
        for q in (-1, -.5, 0, .5, 1):
            arch = 0.075 * (1 - q * q) + 0.02 if high == 1 else 0
            a, b = hull(low, -1), hull(high, -1)
            up = Vector((0, 0, arch))
            section = [Vector((q * (a.x - .02), a.y + .012, a.z + .004)), Vector((q * (b.x - .02), b.y + .012, b.z - .004)) + up,
                       Vector((q * (b.x - .02), b.y - .055, b.z - .004)) + up, Vector((q * (a.x - .02), a.y - .055, a.z + .004))]
            sections.append(section)
        boat.board(sections, "plank", 0.016, outer=True, tone=(-.3, .35, 0)[number])
    line = [(hull(1, 1).y - .06, sheer(-2.35) + .19), (hull(1, 1).y - .035, sheer(-2.35) + .05)]
    line += [(hull(u, 1).y, hull(u, 1).z) for u in (.8, .55, .3, .1)]
    line += [(y, keel(y) - .005) for y in (-1.82, -1.45, -.9, 0, .9, 1.77)]
    sections = []
    for i, (y, z) in enumerate(line):
        ahead, behind = line[max(i - 1, 0)], line[min(i + 1, len(line) - 1)]
        way = Vector((0, behind[0] - ahead[0], behind[1] - ahead[1])).normalized()
        out = Vector((0, way.z, -way.y))
        share = clamp((i - 5) / 3)
        wide, deep = 0.078 - .02 * share, 0.085 - .035 * share
        # Its head is a little bigger, cut by hand.
        wide += 0.012 * (i == 0)
        spot = Vector((0, y, z))
        x = Vector((wide, 0, 0))
        sections.append([spot - x + out * deep, spot + x + out * deep, spot + x - out * .055, spot - x - out * .055])
    boat.board(sections, "timber", 0.026, outer=True, tone=-0.1)
    # The corner that holds the two rims together at the bow, of three short planks.
    for number, (back, front) in enumerate(((-1.68, -1.855), (-1.865, -2.035), (-2.045, -2.20))):
        sections = []
        for q in (-1, 0, 1):
            section = []
            for y, up in ((back, .030), (front, .030), (front, -.030), (back, -.030)):
                section.append((q * max(half(1, y) - .05, .03), y, sheer(y) + up + .006 * (number % 2)))
            sections.append(section)
        boat.board(sections, "timber", 0.014, tone=(.2, -.25, .1)[number])


def add_floor(boat):
    edges = [-.72, -.475, -.235, .005, .24, .485, .72]
    for number, (a, b) in enumerate(zip(edges, edges[1:])):
        def reach(x):
            """How far to the bow there is room for this edge."""
            return next(y / 100 for y in range(-182, 160) if inside(y / 100, FLOOR + keel(y / 100)) > abs(x) + 0.015)
        front, gap, sections = (reach(a), reach(b)), 0.006, []
        front = tuple(y + 0.03 * wobble(number * 1.9, 4.4) + 0.02 for y in front)
        for t in (0, .22, .45, .7, 1):
            left, right = front[0] + (1.62 - front[0]) * t, front[1] + (1.62 - front[1]) * t
            lift = 0.010 * wobble(number * 2.7, t * 2.2)
            tops = FLOOR + keel(left) + lift, FLOOR + keel(right) + lift * .4
            sections.append([(a + gap, left, tops[0]), (b - gap, right, tops[1]), (b - gap, right, tops[1] - .05), (a + gap, left, tops[0] - .05)])
        strip, lengths = boat.board(sections, "floor", 0.013, hide=(2,), density=1.12, tone=(.3, -.4, .15, -.1, .45, -.3)[number])
        strip.more["nails"] = [(lengths[-1] * t, 0, v) for t in (.035, .965) for v in (.22, .78)]


def sag(x):
    """How far the seat bends down under him."""
    return SAG * math.cos(clamp(abs(x) / 0.95) * math.pi / 2) ** 1.6


def add_seats(boat):
    y, z = SEAT
    planks = [(y - .295, y - .012, z, True), (y + .012, y + .285, z, True), (1.26, 1.49, .53, False), (1.51, 1.74, .54, False)]
    for number, (front, back, height, his) in enumerate(planks):
        sections = []
        for q in ((-1, -.72, -.46, -.22, 0, .22, .46, .72, 1) if his else (-1, -.4, .4, 1)):
            section = []
            for edge, up in ((front, .0), (back, .0), (back, -.075), (front, -.075)):
                x = q * (inside(edge, height - .03) + .012)
                # The front plank gave way more than the other one.
                drop = sag(x) * (1.0 if number == 0 else 0.82) if his else 0.006 * wobble(q, number)
                section.append((x, edge + (0.012 * wobble(q * 3, edge * 9) if his else 0), height + up - drop))
            sections.append(section)
        strip, lengths = boat.board(sections, "seat", 0.022, tone=(.2, -.15, .1, -.3)[number], his=his, density=1.12)
        strip.more["nails"] = [(lengths[-1] * t, 0, v) for t in (.045, .955) for v in (.25, .75)]
    for side in (-1, 1):
        # What the seats rest on.
        sections = []
        for at in (-.32, .25, .85, 1.35, 1.72):
            x, top = inside(at, z - .08), z - .076 + .075 * clamp((at - .5) / .75)
            sections.append([flip(Vector(p), side) for p in ((x - .05, at, top - .085), (x - .05, at, top), (x + .015, at, top), (x + .015, at, top - .085))])
        boat.board(sections, "timber", 0.012, hide=(2,), tone=-0.4)


# ---------------------------------------------------------------- oars

PIVOT = 0.47            # y of the pins that hold an oar


def add_oar(boat, grip, tip, flat):
    """A thick shaft with a grip and a wide blade. flat is the direction the blade looks to."""
    grip, tip = Vector(grip), Vector(tip)
    way = (tip - grip).normalized()
    long = (tip - grip).length
    places = [(0, .034, .034), (.30, .034, .034), (.33, .048, .048), (long * .45, .045, .045), (long - .86, .040, .040), (long - .70, .062, .040),
              (long - .52, .118, .032), (long - .28, .142, .026), (long - .06, .136, .022), (long, .110, .018)]
    points = [grip + way * at + Vector((0, 0, 1)) * 0.012 * math.sin(at * 2.2) for at, _, _ in places]
    boat.rod(points, [(a, b) for _, a, b in places], "oar", sides=8, flat=Vector(flat), grip=.33, blade=long - .70)


def add_oars(boat):
    for side in (-1, 1):
        x, z = half(1, PIVOT), sheer(PIVOT) + .045
        block = (x - .085, x + .065, z - .01, z + .045)
        a, b, low, high = block
        boat.board([[flip(Vector(p), side) for p in ((b, y, low), (b, y, high), (a, y, high), (a, y, low))] for y in (PIVOT - .20, PIVOT + .20)],
                   "timber", 0.014, tone=-0.5)
        for y in (PIVOT - .105, PIVOT + .105):
            boat.rod([(side * (x - .01), y, z), (side * (x - .005), y, z + .21)], [.030, .025], "oar", sides=6, flat=Vector((1, 0, 0)))
    # One waits between its pins with the blade in the water, and the other one lies inside.
    pin = Vector((-half(1, PIVOT), PIVOT, sheer(PIVOT) + .045 + .045 + .05))
    way = (Vector((-2.35, -.42, -0.03)) - pin).normalized()
    add_oar(boat, pin - way * 1.02, pin + way * 1.72, (0, 0.05, 1))
    seat, stern = Vector((.66, SEAT[0], SEAT[1] - sag(.66) + .048)), Vector((.50, 1.90, sheer(1.9) + .085 + .045))
    way = (stern - seat).normalized()
    add_oar(boat, seat - way * .62, stern + way * .62, (0.12, 0, 1))


# ---------------------------------------------------------------- what he left

def add_yogurt(boat):
    x, y = -.56, SEAT[0] - .01
    slope = math.atan((sag(x + .05) - sag(x - .05)) / .1)
    pot = Matrix.Translation((x, y, SEAT[1] - sag(x) * .93)) @ Matrix.Rotation(slope, 4, "Y") @ Matrix.Rotation(math.radians(3), 4, "X")
    # The same red pot with a wide rim as Assets/Meshes/Interactables/yogurt.fbx, in his size.
    boat.lathe(pot, [(.125, .0), (.137, .012), (.160, .275), (.163, .285), (.196, .288), (.203, .296), (.203, .312), (.196, .320), (.158, .320),
                     (.150, .312), (.146, .250)], "pot", sides=16)
    boat.lathe(pot, [(.150, .285), (.146, .300), (.128, .322), (.108, .330), (.104, .345), (.088, .372), (.066, .382), (.060, .398), (.034, .430), (.004, .452)],
               "yogurt", sides=14, material=YOGURT, swirl=.055)

    def drip(top, out, length, wide):
        """Runs down something and ends in a drop. out is where that side looks to."""
        top, out = Vector(top), Vector(out).normalized()
        down = Vector((0, 0, -1))
        points = [top + down * length * t + out * o for t, o in ((-.14, -.045), (.02, .004), (.45, .008), (.78, .012), (.93, .014), (1.0, .008))]
        sizes = [(wide * a, wide * b) for a, b in ((1.5, .30), (1.35, .5), (.80, .45), (.95, .7), (.75, .6), (.3, .25))]
        boat.rod(points, sizes, "yogurt", sides=6, flat=out, material=YOGURT, density=.01, close=(False, True))

    def spill(at, sizes, seed, tilt=0.0):
        """A flat puddle with a round, uneven edge."""
        place = Matrix.Translation(at) @ Matrix.Rotation(tilt, 4, "Y")
        sides, rings = 14, []
        for share, high, lean in ((1.0, -.004, 1.0), (.95, .012, .9), (.72, .022, .25)):
            ring = []
            for j in range(sides):
                angle = 2 * math.pi * j / sides
                c, d = math.cos(angle), math.sin(angle)
                reach = share * (1 + .32 * noise.noise(Vector((c * 1.6, d * 1.6, seed))) + .06 * math.sin(angle * 3 + seed))
                ring.append(boat.part.vertex(place @ Vector((c * reach * sizes[0], d * reach * sizes[1], high)),
                                             place.to_3x3() @ Vector((c * lean, d * lean, 1.0 - .5 * lean))))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for j in range(sides):
                k = (j + 1) % sides
                boat.face([a[j], a[k], b[k], b[j]], None, [(0, 0)] * 4, YOGURT)
        boat.face(rings[-1], None, [(0, 0)] * sides, YOGURT)

    turn = pot.to_3x3()
    # It runs over the rim on the side of the bow.
    spill(pot @ Vector((.045, -.115, .318)), (.150, .090), 3.0, slope)
    for angle, long, wide in ((-98, .135, .034), (-66, .075, .028), (-128, .070, .026), (-36, .100, .030)):
        way = Vector((math.cos(math.radians(angle)), math.sin(math.radians(angle)), 0))
        drip(pot @ (way * .197 + Vector((0, 0, .322))), turn @ way, long, wide)
    front = SEAT[0] - .295
    spill((x + .13, front + .085, SEAT[1] - sag(x + .13)), (.115, .080), 2.0, slope)
    for at, long, wide in ((x + .10, .15, .026), (x + .175, .085, .020)):
        drip((at, front + .004, SEAT[1] - sag(at) + .006), (0, -1, 0), long, wide)
    spill((x + .13, front - .06, FLOOR + .004), (.085, .065), 5.0)
    spill((x + .27, front - .13, FLOOR + .004), (.030, .026), 8.0)
    # A wooden spoon, standing in it.
    base, end = pot @ Vector((.05, .03, .30)), pot @ Vector((.215, .10, .665))
    boat.rod([base, base.lerp(end, .3), base.lerp(end, .62), base.lerp(end, .80), base.lerp(end, .92), end],
             [(.024, .018), (.022, .018), (.027, .019), (.056, .020), (.064, .020), (.042, .016)], "oar", sides=6, flat=Vector((-1, .3, .4)), grip=0, blade=.33)


def add_fur(boat):
    """Tufts of his fur, caught where he squeezes in and out."""
    strips = [boat.strip("fur", .22, [(0, .10)], density=1.4, shade=i % 3, bevel=0) for i in range(6)]
    rim = lambda t, side: flip(hull(1, t), side) + Vector((0, 0, .045))  # noqa: E731
    out = lambda t, side: flip(outwards(1, t), side)  # noqa: E731
    seat = SEAT[0] - .29
    tufts = [
        # On the rim next to his seat, on both sides, over the outside.
        (rim(.10, 1) + out(.10, 1) * .02, out(.10, 1) + Vector((0, 0, .05)), Vector((0, 0, 1)), 19, .215, 1.0),
        (rim(.30, -1) + out(.30, -1) * .01, out(.30, -1) + Vector((0, 0, .10)), Vector((0, 0, 1)), 16, .19, .95),
        # On the broken edge of the seat.
        (Vector((.13, seat + .02, SEAT[1] - sag(.13) + .004)), Vector((0.1, -1, .05)), Vector((0, 0, 1)), 15, .18, 1.0),
        # On the rim at the bow, where he holds on to push it.
        (rim(.86, 1) + out(.86, 1) * .02, out(.86, 1) + Vector((0, 0, .08)), Vector((0, 0, 1)), 14, .18, 1.0),
    ]
    count = 0
    for number, (root, way, up, many, length, droop) in enumerate(tufts):
        way = way.normalized()
        across = way.cross(up).normalized()
        for i in range(many):
            # Two layers, the shorter one on top, like a small patch of his coat.
            top = i >= math.ceil(many * .58)
            row = i - math.ceil(many * .58) if top else i
            spread = 2 * row / max((many - math.ceil(many * .58) if top else math.ceil(many * .58)) - 1, 1) - 1
            a, b = wobble(i * 1.7, number * 3.1), wobble(i * 2.9, number * 1.3 + 9)
            direction = way + across * (spread * .62 + a * .35) + up * (.10 * top + .20 * b)
            spot = root + across * spread * (.060 if top else .095) - way * .02 * top + up * (.012 * top + .004 * (i % 2))
            size = length * (1 - .20 * abs(spread) + .30 * b) * (.80 if top else 1)
            boat.lock(strips[count % 6], spot, direction, up, size, .080 + .030 * a, droop * (1 + .5 * a))
            count += 1


def foot_shade(x, y):
    """Where his feet wore the floor: more than 0 inside, in meters. The same outline as his feet in BigFoot/shapes.py."""
    size, middle = FEET
    p, q = np.abs(x) / size + .07, (y - middle) / size
    toes = ((.385, -.430, .155), (.595, -.470, .128), (.745, -.425, .116), (.855, -.350, .098), (.940, -.250, .086))

    def egg(cx, cy, rx, ry):
        return (1 - np.hypot((p - cx) / rx, (q - cy) / ry)) * min(rx, ry)
    # A gap between the toes and the sole makes it read as a foot.
    sole = np.maximum(egg(.60, .02, .33, .31), egg(.55, .33, .235, .34))
    return size * np.maximum.reduce([sole] + [r * .88 - np.hypot(p - a, q - (b - .045)) for a, b, r in toes])


def make():
    """The boat with the places of its texture already set. Returns its Part and its strips."""
    boat = Boat()
    add_hull(boat)
    add_floor(boat)
    add_seats(boat)
    add_oars(boat)
    add_yogurt(boat)
    add_fur(boat)
    boat.strips = [one for one in boat.strips if one.kind != "yogurt"]
    scale = pack(boat.strips)
    part = boat.part
    known = set(boat.strips)
    part.uvs = [[one[0].uv(one[1], one[2]) if one[0] in known else (0.5, 0.5) for one in face] for face in part.uvs]
    print(f"BOAT {part.triangles()} triangles, {len(boat.strips)} strips, {scale:.0f} pixels in a meter")
    return part, boat.strips
