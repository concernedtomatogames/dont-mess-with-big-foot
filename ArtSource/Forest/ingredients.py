"""What Bigfoot puts into his special yogurts, besides mushrooms: a bush with berries, and a beehive on a stump with honey.

forest_models.py makes them, with three levels of detail each. Coordinates are Blender's, in meters: z is up and the front looks to -y.
"""
import math

from mathutils import Matrix, Vector, noise

from shapes import Ball, Part, Trunk, add_balls, add_leaf_groups, add_stump, add_tube, nearest_on, smooth, smooth_normals

UP = Vector((0, 0, 1))


def add_ball(part, center, radius, sides, rows, material, tone, axis=UP):
    """A small round thing with smooth normals. The end that axis points to is darker."""
    turn = UP.rotation_difference(axis).to_matrix()
    rings = []
    for row in range(1, rows):
        down = math.pi * row / rows
        ring = []
        for i in range(sides):
            angle = 2 * math.pi * (i + 0.5 * (row % 2)) / sides
            out = turn @ Vector((math.sin(down) * math.cos(angle), math.sin(down) * math.sin(angle), math.cos(down)))
            ring.append((part.vertex(center + out * radius, out), (0.5, tone(out, down))))
        rings.append(ring)
    for end, ring, down in ((turn @ UP, rings[0], 0), (turn @ -UP, rings[-1], math.pi)):
        tip = (part.vertex(center + end * radius, end), (0.5, tone(end, down)))
        for a, b in zip(ring, ring[1:] + ring[:1]):
            part.face([a[0], b[0], tip[0]], [a[1], b[1], tip[1]], material)
    for upper, lower in zip(rings, rings[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            corners = (upper[i], upper[j], lower[j], lower[i])
            part.face([c[0] for c in corners], [c[1] for c in corners], material)


# ---------------------------------------------------------------- berries

def berry_bush(shade_of):
    """shade_of is the one of the other bushes."""
    leaves = "Autumn_LeavesGold"
    shapes = [Ball(center, size, 40, 21 + i * 3) for i, (center, size) in enumerate((
        ((0, 0, .5), (.8, .76, .68)), ((.68, .12, .34), (.52, .5, .46)), ((-.62, -.16, .36), (.56, .52, .5)), ((.08, .5, .36), (.5, .46, .46))))]
    shade = shade_of(shapes, -0.1, 1.2)
    middle = sum((b.center for b in shapes), Vector()) / len(shapes)
    spots = berry_spots(shapes, middle)

    def level(plates, edge, rows, sides, rings):
        part = Part()
        add_balls(part, shapes, leaves, shade, plates, edge)
        skin = nearest_on(part, 0)
        if rows:
            add_leaf_groups(part, spots, skin, 0.25, leaves, rows)
        for number, spot in enumerate(spots):
            at, out = skin(spot)
            down = (-UP - out * -UP.dot(out)).normalized()
            side = out.cross(down)
            # They hang below the three leaves, the biggest in the middle.
            cluster = [(0.0, .10, 1.15), (-.085, .15, .97), (.085, .16, 1.02), (-.02, .225, .95), (.065, .27, .8)]
            if not sides:
                add_ball(part, at + down * .18 + out * .05, .125, 5, 3, "Autumn_Berry", lambda o, d: 0.55 + 0.25 * o.z)
                continue
            for i, (across, below, size) in enumerate(cluster):
                radius = 0.062 * size * (1 + 0.12 * noise.noise(Vector((number * 2.1, i * 1.7, 3.3))))
                spot_, normal = skin(at + side * across + down * below, 0.15)
                center = spot_ + normal * radius * (0.85 if i else 1.25)
                eye = (normal + down * 0.55).normalized()
                add_ball(part, center, radius, sides, rings, "Autumn_Berry",
                         lambda o, d, i=i: min(0.95, 0.60 + 0.25 * o.z + 0.05 * (i % 3)), eye)
                if rows:
                    add_star(part, center + eye * radius * 1.01, eye, radius * 0.62)
        return part

    return [level(1.0, 0.04, 3, 7, 3), level(0.8, 0, 0, 4, 3), level(0.42, 0, 0, 0, 0)]


def berry_spots(shapes, middle):
    """All around the bush, the most on the biggest ball, so there are berries on every side."""
    spots = []
    for number, ball in enumerate(shapes):
        out = ball.center - middle
        for i in range(6 if number == 0 else 3):
            # Higher and lower, one after the other.
            way = 2 * math.pi * (i / 6 + 0.04) if number == 0 else math.atan2(out.y, out.x) + math.radians((-65, 0, 65)[i])
            high = 0.52 if i % 2 else (0.80 if number == 0 else 0.12)
            flat = math.sqrt(1 - high * high)
            point = ball.center + Vector([a * b for a, b in zip((math.cos(way) * flat, math.sin(way) * flat, high), ball.size)])
            if all(other.share(point) > 1.12 for other in shapes if other is not ball) and all((point - p).length > 0.30 for p in spots):
                spots.append(point)
    return spots


def add_star(part, at, out, size):
    """The dry crown of a berry."""
    side = out.orthogonal().normalized()
    points = []
    for i in range(10):
        way = Matrix.Rotation(math.pi * i / 5, 3, out) @ side
        points.append(part.vertex(at + way * size * (1 if i % 2 == 0 else 0.42) - out * size * (0.17 if i % 2 == 0 else 0), out))
    part.face(points, [(0.5, 0.1)] * 10, "Autumn_Berry")


# ---------------------------------------------------------------- honey

STUMP = Trunk(0.62, 0.47, [(15, .42, 10), (95, .5, -12), (175, .45, 12), (238, .46, -8)], top=1.0, seed=11.9, root_height=.42)
HIVE, WIDE, BANDS = 0.80, 0.385, 6
FLOOR = 0.60  # The top of the stump.
# In the middle of the stump, which isn't straight.
MIDDLE = STUMP.middle(FLOOR)
LEAN = Matrix.Rotation(math.radians(4), 3, "Y") @ Matrix.Rotation(math.radians(-3), 3, "X")


def hive_radius(share, bands=True):
    """share goes from 0 at the bottom to 1 at the top."""
    wide = WIDE * math.sqrt(max(1 - ((share - 0.2) / 0.802) ** 2, 0.0))
    if not bands:
        return wide * 1.02
    # Rolls of straw, one on top of the other.
    along = share * BANDS % 1
    return wide * (0.93 + 0.12 * math.sin(math.pi * along) ** 0.6)


def on_hive(angle, share, out=0.0, bands=True):
    wide = hive_radius(share, bands) + out
    wide *= 1 + 0.035 * noise.noise(Vector((math.cos(angle) * 1.3, math.sin(angle) * 1.3, share * 2.2 + 5)))
    return LEAN @ Vector((wide * math.cos(angle), wide * math.sin(angle), share * HIVE)) + MIDDLE


def add_hive(part, sides, steps):
    shares = [0.0] + [(band + step) / BANDS for band in range(BANDS) for step in steps if (band + step) / BANDS < 0.96] + [0.96, 0.995]
    angles = [2 * math.pi * i / sides for i in range(sides + 1)]
    rings = [[on_hive(a, s, bands=len(steps) > 1) for a in angles] for s in shares]

    def tone(share, angle):
        along = share * BANDS % 1
        crease = 0.34 * (1 - math.sin(math.pi * along) ** 0.5) if len(steps) > 1 else 0.1
        # Each roll is a bit different, and straw is never even.
        straw = 0.10 * noise.noise(Vector((math.cos(angle) * 5, math.sin(angle) * 5, share * 40)))
        return min(max(0.62 + 0.26 * share - crease + straw + 0.05 * (int(share * BANDS) % 2), 0.05), 0.97)

    uvs = [[(0.5, tone(s, a)) for a in angles] for s in shares]
    add_tube(part, rings, uvs, smooth_normals(rings), "Autumn_Hive", close=True)


# Where the honey runs down: direction in degrees, how far, and how wide.
DRIPS = [(-118, .40, .21), (-76, .16, .18), (-36, .46, .22), (12, .20, .19), (56, .44, .23), (104, .18, .18), (150, .46, .23), (198, .24, .19)]


def add_honey_on_top(part, sides, rows):
    angles = [2 * math.pi * i / sides for i in range(sides + 1)]

    def reach(angle):
        far = 0.20
        for way, more, wide in DRIPS:
            offset = (angle - math.radians(way) + math.pi) % (2 * math.pi) - math.pi
            # Round at the end, not pointed.
            far += more * math.exp(-(offset / wide) ** 4)
        return min(far, 0.72)

    rings = []
    for row in range(rows + 1):
        t = row / rows
        ring = []
        for angle in angles:
            far = reach(angle)
            # Thin on top, thick at the tip of each drop, and round at its end.
            thick = (0.018 + 0.034 * smooth(0.3, 0.85, t) * (0.5 + far)) * (1 - smooth(0.86, 1.0, t)) - 0.006 * (t == 1)
            ring.append(on_hive(angle, 0.997 - t ** 1.25 * far, thick + 0.012, bands=False))
        rings.append(ring)
    uvs = [[(0.5, 0.5)] * (sides + 1) for _ in rings]
    # From the bottom to the top, like the other tubes.
    add_tube(part, rings[::-1], uvs, smooth_normals(rings[::-1]), "Autumn_Honey", close=True)


def add_door(part, sides, fine):
    """A round hole at the front, with a roll of straw around it."""
    angle, share = math.radians(-82), 0.27
    middle = on_hive(angle, share, 0.012, bands=False)
    out = LEAN @ Vector((math.cos(angle), math.sin(angle), 0.12)).normalized()
    side = out.cross(UP).normalized()
    up = side.cross(out)
    ways = [side * math.cos(2 * math.pi * i / sides) + up * math.sin(2 * math.pi * i / sides) for i in range(sides + 1)]
    part.face([part.vertex(middle + w * 0.088 + out * 0.008, out) for w in ways[:-1]], [(0.5, 0.5)] * sides, "Autumn_Hole")
    if not fine:
        return
    rings, normals = [], []
    for i in range(6):
        turn = math.pi * (i / 5) * 1.1
        rings.append([middle + w * (0.105 - 0.030 * math.cos(turn)) + out * (0.030 * math.sin(turn) - 0.002) for w in ways])
        normals.append([-w * math.cos(turn) + out * math.sin(turn) for w in ways])
    add_tube(part, rings, [[(0.5, 0.60 + 0.3 * math.sin(math.pi * i / 5))] * (sides + 1) for i in range(6)], normals, "Autumn_Hive")


def add_drool(part, sides, rows):
    """Honey that runs out of the door, down to the wood."""
    middle, half, start = math.radians(-82), 0.17, 0.17
    rings = []
    for row in range(rows + 1):
        t = row / rows
        # Round at its end, and wider there.
        wide = half * (0.75 + 0.35 * smooth(0.3, 0.8, t)) * math.sqrt(max(1 - max((t - 0.7) / 0.3, 0) ** 2, 0.004))
        thick = 0.022 + 0.022 * smooth(0.4, 0.85, t)
        ring = []
        for i in range(sides + 1):
            across = 2 * i / sides - 1
            ring.append(on_hive(middle + across * wide, start * (1 - t) + 0.012, thick * math.sqrt(max(1 - across * across, 0)) * min(wide / 0.08, 1) + 0.008, bands=False))
        rings.append(ring)
    normals = []
    for ring in rings:
        center = (ring[0] + ring[-1]) / 2 - LEAN @ Vector((math.cos(middle), math.sin(middle), 0)) * 0.05
        normals.append([(p - center).normalized() for p in ring])
    add_tube(part, rings, [[(0.5, 0.5)] * (sides + 1) for _ in rings], normals, "Autumn_Honey")


def add_comb(part, fine):
    """A piece of honeycomb that leans on the stump, with honey in some of its cells."""
    size, deep, wall = 0.062, 0.085, 0.76
    turn = Matrix.Rotation(math.radians(28), 3, "Z") @ Matrix.Rotation(math.radians(62), 3, "X")
    place = Vector((.50, -.66, .20))
    cells = [(q, r) for r in range(-2, 3) for q in range(-3, 4) if abs(q + r / 2) < 2.3 and (q, r) not in ((2, -2), (-2, 2), (-1, -2), (1, 2), (-3, 2), (3, -2))]

    def world(x, y, z):
        return place + turn @ Vector((x, y, z))

    out = turn @ UP
    taken = set(cells)
    for number, (q, r) in enumerate(cells):
        x, y = size * math.sqrt(3) * (q + r / 2), size * 1.5 * r
        corners = [(math.cos(math.pi * (i / 3 + 1 / 6)), math.sin(math.pi * (i / 3 + 1 / 6))) for i in range(6)]
        full = (q * 5 + r * 3) % 4 != 0
        floor = deep * (0.88 if full else 0.35)
        rim = [part.vertex(world(x + a * size, y + b * size, deep), out) for a, b in corners]
        if fine:
            lip = [part.vertex(world(x + a * size * wall, y + b * size * wall, deep), out) for a, b in corners]
            for i in range(6):
                j = (i + 1) % 6
                part.face([rim[i], rim[j], lip[j], lip[i]], [(0.5, 0.95)] * 4, "Autumn_Comb")
                a, b = corners[i], corners[j]
                inwards = turn @ -Vector((a[0] + b[0], a[1] + b[1], 0)).normalized()
                walls = [part.vertex(world(x + c[0] * size * wall, y + c[1] * size * wall, z), inwards) for c, z in ((a, deep), (b, deep), (b, floor), (a, floor))]
                part.face(walls, [(0.5, 0.75), (0.5, 0.75), (0.5, 0.3), (0.5, 0.3)], "Autumn_Comb")
            bottom = [part.vertex(world(x + a * size * wall, y + b * size * wall, floor), out) for a, b in corners]
        else:
            bottom = rim
        part.face(bottom, [(0.5, 0.35)] * 6, "Autumn_Honey" if full else "Autumn_Comb")
        # The sides, only where there is no other cell.
        for i, step in enumerate(((0, 1), (-1, 1), (-1, 0), (0, -1), (1, -1), (1, 0))):
            if (q + step[0], r + step[1]) in taken:
                continue
            a, b = corners[i], corners[(i + 1) % 6]
            away = turn @ Vector((a[0] + b[0], a[1] + b[1], 0)).normalized()
            walls = [part.vertex(world(x + c[0] * size, y + c[1] * size, z), away) for c, z in ((a, deep), (b, deep), (b, 0), (a, 0))]
            part.face(walls, [(0.5, 0.8), (0.5, 0.8), (0.5, 0.45), (0.5, 0.45)], "Autumn_Comb")


def beehive():
    def level(number):
        part = Part()
        sides, heights = ((32, [-.25, -.06, .04, .12, .22, .36, .52, .62]), (16, [-.2, .02, .14, .34, .62]), (8, [-.1, .15, .62]))[number]
        add_stump(part, STUMP, sides, heights)
        add_hive(part, *((24, (0, .22, .5, .78)), (14, (0, .5)), (8, (0.5,)))[number])
        add_honey_on_top(part, *((48, 8), (20, 5), (10, 2))[number])
        add_door(part, *((14, True), (8, False), (6, False))[number])
        if number < 2:
            add_drool(part, *((8, 8), (4, 4))[number])
            add_comb(part, number == 0)
        return part
    return [level(0), level(1), level(2)]
