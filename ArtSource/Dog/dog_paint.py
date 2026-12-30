"""The colors and the relief of Yogurt. Everything is a function of the place on the dog, so the texture has no seams.

The patches and the strokes of the chest are drawn in pixels of reference.jpg and reach the dog through its two cameras.
"""
import numpy as np

import dog_shape as ds
from dog_shape import mirrored, noise, normalize, photo, smoothstep, v
from shapes import linear

CLAY, CLAY_LIGHT, CLAY_DARK = linear("D9C2A4"), linear("E8D4B8"), linear("A98F6E")
OCHRE, OCHRE_LIGHT, OCHRE_DARK = linear("CB8132"), linear("DD9C46"), linear("9A5820")
SPECK, SPECK_RED = linear("4A3426"), linear("8A5638")
LINE, NOSE_COLOR = linear("2E1C17"), linear("35141A")
INSIDE, TONGUE_COLOR = linear("6A2F28"), linear("C4705C")
TEAL, TEAL_DARK = linear("2F8C94"), linear("17545E")
GOLD, GOLD_DARK, LETTER = linear("E2B94E"), linear("A87A28"), linear("4A2414")

HEAD_PATCH = [(1088, 128), (1096, 139), (1112, 143), (1118, 152), (1135, 147), (1150, 151), (1160, 160), (1170, 162), (1166, 176), (1160, 192),
              (1151, 187), (1138, 194), (1121, 203), (1122, 214), (1128, 223), (1119, 240), (1113, 250), (1112, 288), (1108, 295), (1102, 284),
              (1098, 268), (1091, 288), (1082, 278), (1070, 286), (1063, 264), (1051, 256), (1043, 240), (1040, 215), (1036, 180), (1036, 128)]
FLANK_PATCH = [(970, 370), (985, 367), (998, 374), (1005, 388), (1012, 398), (1027, 411), (1029, 428), (1024, 443), (1008, 447), (1000, 440),
               (985, 435), (972, 432), (972, 420), (979, 412), (976, 404), (971, 398), (968, 385)]
BACK_PATCH = [(866, 313), (880, 306), (895, 299), (914, 292), (906, 309), (897, 319), (880, 317)]
TAIL_PATCH = [(712, 272), (735, 272), (751, 290), (776, 312), (766, 332), (745, 343), (727, 360), (712, 380), (698, 392), (700, 365), (706, 345),
              (698, 322), (688, 300), (700, 288)]
STROKES = [(318, 341, 318, 353), (323, 343, 329, 372), (331, 345, 337, 375), (341, 346, 345, 362), (342, 360, 348, 385), (353, 367, 354, 383),
           (300, 355, 306, 365), (287, 372, 297, 386), (312, 362, 303, 385), (318, 382, 308, 400), (350, 385, 348, 412), (359, 392, 358, 410),
           (365, 412, 368, 440), (283, 402, 288, 420), (299, 398, 294, 412), (296, 415, 292, 430), (322, 392, 330, 408), (323, 402, 325, 418),
           (312, 400, 306, 418), (318, 425, 314, 440), (302, 420, 299, 436), (295, 432, 298, 446), (330, 424, 326, 440), (338, 425, 328, 450),
           (349, 440, 340, 455), (344, 432, 334, 444), (353, 420, 350, 430), (310, 440, 303, 455), (290, 382, 284, 395)]
FEET = [(0.072, -0.183), (0.081, 0.191)]


def polygon(q, corners):
    """Distance in pixels to a shape drawn on the photo; negative inside."""
    best, inside = np.full(len(q), 1e9), np.zeros(len(q), dtype=bool)
    corners = np.asarray(corners, dtype=float)
    for a, b in zip(corners, np.roll(corners, -1, axis=0)):
        ab, aq = b - a, q - a
        h = np.clip(aq @ ab / (ab @ ab), 0, 1)
        best = np.minimum(best, np.hypot(*(aq - h[:, None] * ab).T))
        crosses = (a[1] > q[:, 1]) != (b[1] > q[:, 1])
        inside ^= crosses & (q[:, 0] < ab[0] * (q[:, 1] - a[1]) / (ab[1] or 1e-9) + a[0])
    return np.where(inside, -best, best)


def ochre(p):
    """1 where the clay is painted orange."""
    ragged = 2.2 * noise(p, 0.009) + 1.3 * noise(p + 3, 0.0035)
    right = mirrored(p) * v(-1, 1, 1)
    q = photo(right, ds.SIDE)
    blaze = 0.019 + 0.017 * smoothstep(0.498, 0.516, p[:, 2])
    own, d = photo(p, ds.SIDE), np.full(len(p), 99.0)
    x, y, z = p.T
    for where, seen, patch in ((((y < -0.08) & (z > 0.33)), q, HEAD_PATCH), ((x < -0.02) & (y < 0) & (z < 0.33), own, FLANK_PATCH),
                               ((z > 0.30) & (x < 0.03) & (np.abs(y) < 0.08), own, BACK_PATCH), ((y > 0.10) & (z > 0.22), own, TAIL_PATCH)):
        d[where] = np.minimum(d[where], polygon(seen[where], patch))
    head = (y < -0.08) & (z > 0.33)
    d[head] = np.maximum(d[head], (blaze[head] - np.abs(x[head])) * 1000)
    high = (z > 0.44) & (y < -0.08)
    d[high] = np.minimum(d[high], (ds.ears(p[high]) - 0.0035) * 1000)
    return smoothstep(0.8, -0.8, d + ragged)


def stroke_depth(p):
    """1 in the middle of the strokes cut into the chest, and a low ridge around them."""
    cut, ridge = np.zeros(len(p)), np.zeros(len(p))
    m = (p[:, 1] < -0.13) & (p[:, 2] > 0.17) & (p[:, 2] < 0.36)
    if m.any():
        q = photo(p[m], ds.FRONT)
        best = np.full(len(q), 99.0)
        for x0, y0, x1, y1 in STROKES:
            a, ab = np.array([x0, y0], float), np.array([x1 - x0, y1 - y0], float)
            h = np.clip((q - a) @ ab / (ab @ ab), 0, 1)
            wide = 0.70 + 0.85 * np.sin(np.pi * np.clip(h * 0.9 + 0.08, 0, 1))
            best = np.minimum(best, np.hypot(*(q - a - h[:, None] * ab).T) / wide)
        cut[m], ridge[m] = smoothstep(2.6, 0.4, best), np.exp(-((best - 3.6) / 1.1) ** 2)
    return cut, ridge


def combed(p):
    """The strands under the ears: their height from 0 to 1, and how much of them there is."""
    q = photo(mirrored(p) * v(-1, 1, 1), ds.SIDE)
    x, y = q[:, 0], q[:, 1]
    much = smoothstep(1036, 1048, x) * smoothstep(1126, 1108, x) * smoothstep(196, 214, y) * smoothstep(306, 276, y)
    much = much * (np.abs(p[:, 0]) > 0.02) * (p[:, 1] < -0.08)
    phase = (x + 7 * np.sin(y / 26 + x / 40) + 6 * noise(p, 0.02) + 1.8 * noise(p, 0.008)) / 5.6
    f = phase - np.floor(phase)
    return np.sin(np.pi * f) ** 0.7 * (0.75 + 0.25 * np.sin(np.floor(phase) * 2.4)), much


def toe_lines(p):
    """1 on the three lines of every foot."""
    q, out = mirrored(p), np.zeros(len(p))
    for x, y in FEET:
        dy = p[:, 1] - y
        m = (dy < -0.012) & (dy > -0.06) & (p[:, 2] < 0.036)
        for n in (-1, 0, 1):
            middle = x + n * 0.0115 + n * 0.0025 * smoothstep(0.03, 0.005, p[:, 2])
            thin = 0.0022 * np.sqrt(np.clip(1 - ((p[:, 2] - 0.0190) / 0.0105) ** 2, 0.0001, 1))
            out = np.maximum(out, m * smoothstep(thin + 0.0006, thin - 0.0004, np.abs(q[:, 0] - middle)))
    return out


def relief(p):
    """The height of the clay over the smooth surface, in meters."""
    cut, ridge = stroke_depth(p)
    strand, much = combed(p)
    h = 0.0010 * noise(p, 0.030) + 0.00065 * noise(p + 5, 0.011) + 0.00032 * noise(p + 9, 0.0040) + 0.00012 * noise(p + 2, 0.0016)
    h = h - 0.0032 * cut + 0.0009 * ridge + 0.0026 * (strand - 0.5) * much
    # The orange is a layer of thicker clay.
    return h + 0.00045 * ochre(p) - 0.0016 * toe_lines(p)


def specks(p, cell, share, small, big, seed):
    """Grains in the clay: at most one per cell of a grid. 1 inside them."""
    q = p / cell + 50 + seed * 7.3
    i = np.floor(q).astype(np.int64)
    f = q - i
    code = (i[:, 0] * 73856093) ^ (i[:, 1] * 19349663) ^ (i[:, 2] * 83492791) ^ (seed * 7919)
    r = [((code * k + 12345 * k) % 1000003 % 1009) / 1009 for k in (16807, 48271, 69621, 39373, 40692)]
    radius = (small + (big - small) * r[4] ** 3) / cell
    at = np.column_stack(r[:3]) * (1 - 2 * big / cell) + big / cell
    stretch = v(1, 1, 0.75)
    d = np.linalg.norm((f - at) * stretch, axis=1)
    return (r[3] < share) * smoothstep(radius * 1.15, radius * 0.7, d)


def clay_color(p):
    painted = ochre(p)[:, None]
    cut, _ = stroke_depth(p)
    strand, much = combed(p)
    mottle = noise(p + 1, 0.022)[:, None]
    fine = noise(p + 4, 0.005)[:, None]
    clay = CLAY + (CLAY_LIGHT - CLAY) * np.clip(0.35 + 0.5 * mottle + 0.25 * fine, 0, 1)
    clay = clay + (CLAY_DARK - clay) * (0.95 * cut + 0.5 * much * (1 - strand))[:, None]
    grain = np.maximum(specks(p, 0.0075, 0.85, 0.00035, 0.0013, 1), specks(p, 0.0036, 0.75, 0.00022, 0.00055, 2))[:, None]
    red = specks(p, 0.0110, 0.5, 0.0003, 0.0010, 3)[:, None]
    clay = clay * (1 - 0.78 * grain) + SPECK * 0.78 * grain
    clay = clay * (1 - 0.55 * red) + SPECK_RED * 0.55 * red
    brushed = noise(p * v(1, 1, 0.35) + 8, 0.006)[:, None]
    orange = OCHRE + (OCHRE_LIGHT - OCHRE) * np.clip(0.30 + 0.55 * mottle + 0.45 * brushed, 0, 1)
    dark = np.clip(0.85 * much * (1 - strand) ** 1.5 + 0.30 * np.clip(-brushed[:, 0], 0, 1), 0, 1)[:, None]
    orange = orange + (OCHRE_DARK - orange) * dark
    inner = np.zeros(len(p))
    high = (p[:, 2] > 0.44) & (p[:, 1] < -0.08)
    for ear in (ds.RIGHT_EAR, ds.LEFT_EAR):
        x, y, z = ear.local(p[high])
        z = z - ear.curl * np.clip(x / 0.1, 0, 1.4) ** 2
        for mx, my, rx, ry in ear.lumps:
            deep = smoothstep(1.0, 0.45, np.hypot((x - mx) / (rx - 0.006), (y - my) / (ry - 0.006)))
            inner[high] = np.maximum(inner[high], deep * (z > -0.55 * ear.thick) * (x > 0.004))
    inner[high] *= smoothstep(0.002, 0.012, ds.skull(p[high]))     # only the ear, not the cheek next to it
    orange = orange + (OCHRE_DARK - orange) * 0.5 * inner[:, None]
    orange = orange * (1 - 0.35 * grain) + SPECK * 0.35 * grain
    color = clay * (1 - painted) + orange * painted
    # The line of the closed mouth can hardly be seen, as in the photo.
    way = normalize(ds.MOUTH_TIP - ds.MOUTH_CORNER)
    q = p - ds.MOUTH_CORNER
    lips = smoothstep(0.0010, 0.0002, np.abs(q @ np.cross(way, v(1, 0, 0)))) * smoothstep(-0.002, 0.004, q @ way)
    color = color * (1 - 0.13 * lips[:, None] * v(0.8, 1, 1.1))
    toes = toe_lines(p)[:, None]
    return color * (1 - toes) + LINE * toes


def bent(normal, height, p, e=0.0003):
    """The normal of a surface with a height on top of it."""
    slope = ds.level_and_slope(height, p, e)[1]
    slope -= np.einsum("ij,ij->i", slope, normal)[:, None] * normal
    return normalize(normal - slope)


def surface(kind, p, normal):
    """Color, smoothness and normal of the parts with a texture of their own: 0 skin, 1 mouth, 2 tongue, 3 nose."""
    ones = np.ones(len(p))
    if kind == 0:
        d, n = ds.level_and_slope(ds.body, p, 0.0020)
        n = normalize(n)
        p = p - d[:, None] * n
        return clay_color(p), 0.26 + 0.05 * noise(p, 0.01) - 0.10 * toe_lines(p), bent(n, relief, p)
    if kind == 1:
        deep = smoothstep(-0.300, -0.255, p[:, 1])[:, None]
        return INSIDE * (1 - 0.6 * deep), 0.45 * ones, normal
    if kind == 2:
        groove = np.exp(-(p[:, 0] / 0.0018) ** 2)[:, None]
        return TONGUE_COLOR * (1 - 0.25 * groove) * (1 + 0.08 * noise(p, 0.004)[:, None]), 0.60 * ones, normal
    hole = np.linalg.norm((mirrored(p - ds.NOSE_AT) - v(0.0085, -0.0125, -0.0035)) / v(0.0048, 0.0065, 0.0042), axis=1)
    dark = smoothstep(1.1, 0.7, hole)[:, None]
    return NOSE_COLOR * (1 - 0.85 * dark), 0.78 - 0.4 * dark[:, 0], ds.gradient(ds.nose, p, 0.0006)


# ---------------------------------------------------------------- sheets that several islands share

# YOGURT, scratched by hand: strokes on a grid 1 wide and 1.4 high.
LETTERS = {
    "Y": [[(0.05, 1.4), (0.5, 0.75)], [(0.95, 1.38), (0.5, 0.75), (0.5, 0.0)]],
    "O": [[(0.5 + 0.44 * np.cos(a), 0.7 + 0.68 * np.sin(a)) for a in np.linspace(0, 2 * np.pi, 17)]],
    "G": [[(0.5 + 0.44 * np.cos(a), 0.7 + 0.68 * np.sin(a)) for a in np.linspace(0.75, 5.6, 14)] + [(0.90, 0.62), (0.52, 0.62)]],
    "U": [[(0.08, 1.4), (0.08, 0.45), (0.2, 0.12), (0.5, 0.0), (0.8, 0.12), (0.92, 0.45), (0.92, 1.4)]],
    "R": [[(0.10, 0.0), (0.10, 1.38), (0.6, 1.38), (0.86, 1.2), (0.86, 0.9), (0.6, 0.72), (0.10, 0.70)], [(0.45, 0.70), (0.92, 0.0)]],
    "T": [[(0.0, 1.38), (1.0, 1.38)], [(0.5, 1.38), (0.5, 0.0)]],
}


def name_distance(q):
    """Distance in meters to the letters. q: meters from the middle of the tag."""
    best = np.full(len(q), 9.0)
    size, step = 0.0040, 0.00535
    for i, letter in enumerate("YOGURT"):
        x = (i - 2.5) * step - size / 2
        y = -0.0030 - 0.00055 * abs(i - 2.5) ** 1.5 + 0.0003 * (-1) ** i
        for line in LETTERS[letter]:
            for a, b in zip(line, line[1:]):
                a, b = v(x + a[0] * size, y + a[1] * size), v(x + b[0] * size, y + b[1] * size)
                h = np.clip((q - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
                best = np.minimum(best, np.hypot(*(q - a - h[:, None] * (b - a)).T))
    return best


def sheet(kind, st, size):
    """Color, smoothness and normal of a sheet. st: place from 0 to 1. size: in meters."""
    def flat(height, e=0.0002):
        """The normal of a height drawn on the sheet, in meters."""
        g = [(height(st + d / size) - height(st - d / size)) / (2 * e) for d in (v(e, 0), v(0, e))]
        return normalize(np.column_stack([-g[0], -g[1], np.ones(len(st))]))

    s, t = st[:, 0], st[:, 1]
    where = np.column_stack([st * size, np.full(len(st), kind * 0.1)])
    if kind == 4:       # eight strands: four orange, three of clay and one for the loose hairs
        cell = np.clip(np.floor(s * 8), 0, 7)

        def height(q):
            x = q[:, 0] * 8 - cell - 0.5
            return 0.00035 * np.sin((x * 2.6 + 0.5 * np.sin(q[:, 1] * 4 + cell)) * 2 * np.pi) * smoothstep(1.05, 0.7, q[:, 1])

        ridge = height(st) / 0.0007 + 0.5
        light = (0.20 + 0.45 * t + 0.35 * ridge + 0.10 * np.sin(cell * 2.3))[:, None]
        orange = OCHRE_DARK + (OCHRE_LIGHT - OCHRE_DARK) * np.clip(light * 1.15, 0, 1)
        clay = CLAY_DARK + (CLAY_LIGHT - CLAY_DARK) * np.clip(light * 1.05 + 0.10, 0, 1)
        return np.where((cell < 4)[:, None], orange, clay), np.full(len(st), 0.28), flat(height)
    if kind == 5:       # the same eye as Bigfoot
        x, z = (s - 0.5) / 0.42, (t - 0.5) / 0.42
        r = np.hypot(x, z)
        glow = (smoothstep(0.35, 0.8, r) * smoothstep(0.5, -0.6, z))[:, None]
        color = linear("2B1711") * (1 - glow) + linear("4A2715") * glow
        light = 0.75 * smoothstep(0.24, 0.04, np.hypot(x + 0.28, z - 0.34))[:, None]
        return color * (1 - light) + linear("F2E8D8") * light, np.full(len(st), 0.80), np.tile(v(0, 0, 1), (len(st), 1))
    if kind == 6:       # the lid with the name
        def height(q):
            q = (q - v(0.5, 0.44)) * size
            r = np.hypot(*q.T)
            return -0.0007 * smoothstep(0.00095, 0.0003, name_distance(q)) + 0.0004 * np.exp(-((r - 0.0172) / 0.0007) ** 2)

        q = (st - v(0.5, 0.44)) * size
        letters = smoothstep(0.00082, 0.00055, name_distance(q))[:, None]
        r = np.hypot(*q.T)
        worn = np.clip(0.5 + 0.5 * noise(where, 0.006), 0, 1)[:, None]
        color = GOLD + (GOLD_DARK - GOLD) * (0.25 * worn + 0.55 * smoothstep(0.0185, 0.0205, r)[:, None])
        return color * (1 - letters) + LETTER * letters, 0.52 - 0.2 * letters[:, 0], flat(height)
    if kind == 7:       # rope: strands that go around it
        turns = lambda q: q[:, 0] * 8 + q[:, 1] * 2
        height = lambda q: 0.0013 * np.abs(np.sin(np.pi * turns(q))) ** 0.6
        up = (height(st) / 0.0013)[:, None]
        fiber = 0.10 * np.sin((s * 8 - t * 6) * 2 * np.pi * 3)[:, None]
        return (TEAL_DARK + (TEAL - TEAL_DARK) * up) * (1 + fiber), np.full(len(st), 0.22), flat(height)
    return np.tile(linear("B9A98C"), (len(st), 1)), np.full(len(st), 0.6), np.tile(v(0, 0, 1), (len(st), 1))
