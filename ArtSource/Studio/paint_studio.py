"""Paints Autumn_Studio and its normal map: what the photographers have in their cabin and nobody else has. The map of the forest
is the real one, from layout.json. There are no words anywhere, because the game speaks more than one language.

Run headless from the repository root, after draw_walker.py in ArtSource/Van:
  blender -b --factory-startup -P ArtSource/Studio/paint_studio.py
"""
import json
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Things"), os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
from paint_textures import PALETTE, color, grid, mix, noise, normals, save, step  # noqa: E402
from paint_things import dab, plain, soft, spots  # noqa: E402

with open(os.path.join(HERE, "..", "Props", "layout.json"), encoding="utf-8") as _file:
    LAYOUT = json.load(_file)


def line(distance, wide):
    return np.exp(-(distance / wide) ** 2)


def ink(paint, name, share):
    return mix(paint, color(name), np.clip(share, 0, 1))


def near_path(points, x, y):
    """How far each pixel is from a line of points."""
    far = np.full(x.shape, 1e9)
    for a, b in zip(points, points[1:]):
        dx, dy = b["x"] - a["x"], b["y"] - a["y"]
        t = np.clip(((x - a["x"]) * dx + (y - a["y"]) * dy) / max(dx * dx + dy * dy, 1e-9), 0, 1)
        far = np.minimum(far, np.hypot(x - a["x"] - t * dx, y - a["y"] - t * dy))
    return far


def walker():
    image = bpy.data.images.load(os.path.abspath(os.path.join(HERE, "..", "Van", "walker.png")))
    wide, tall = image.size
    pixels = np.empty(wide * tall * 4, np.float32)
    image.pixels.foreach_get(pixels)
    return pixels.reshape(tall, wide, 4)[..., 3]


def stamp(picture, u, v, left, low, wide, tall):
    rows, columns = picture.shape
    i, j = ((u - left) / wide * columns).astype(int), ((v - low) / tall * rows).astype(int)
    there = (i >= 0) & (i < columns) & (j >= 0) & (j < rows)
    return np.where(there, picture[np.clip(j, 0, rows - 1), np.clip(i, 0, columns - 1)], 0)


def old_paper(u, v, seed, much=.35):
    paint = np.broadcast_to(color("cream"), (*u.shape, 3))
    paint = dab(paint, "tan", much * (.5 + soft(u, v, seed)) + .5 * step(.06, .0, np.minimum.reduce([u, 1 - u, v, 1 - v]) + .02 * spots(u, v, 12, 12, seed + 4)))
    return paint


# ----------------------------------------------------------------

def cork(u, v):
    """Pressed cork with the holes of many pins."""
    grain, crumbs = spots(u, v, 64, 48, 1), spots(u, v, 120, 90, 2)
    paint = np.broadcast_to(color("cardboard"), (*u.shape, 3))
    paint = dab(paint, "tan", .30 + .30 * grain + .25 * soft(u, v, 3))
    paint = dab(paint, "cardboardDark", .55 * step(.25, .6, crumbs) + .25 * np.clip(-soft(u, v, 5), 0, 1))
    paint = dab(paint, "barkLight", .55 * step(.62, .74, spots(u, v, 46, 34, 7)))
    holes = step(.80, .84, spots(u, v, 90, 68, 9))
    # Lighter where older photos have been.
    for x, y, a, b in ((.17, .72, .07, .12), (.55, .30, .08, .13), (.82, .70, .07, .12)):
        edge = np.minimum(a - np.abs(u - x), b - np.abs(v - y))
        paint = dab(paint, "cream", .16 * step(.0, .01, edge))
    return dab(paint, "barkDark", .6 * holes), .5 * grain + .4 * crumbs - 1.5 * holes


def forest_map(u, v):
    """Painted with water colors by somebody who was there, with the colors that the trees have in each part."""
    half = 158
    wave = 2.2 * spots(u, v, 9, 9, 11)
    x, y = (u - .5) * 2 * half + wave, (v - .5) * 2 * half + 2.2 * spots(u, v, 9, 9, 12)
    trees = PALETTE["trees"]
    share = np.clip((x + 136) / 272, 0, .999) * (len(trees) - 1)
    low = np.floor(share).astype(int)
    table = np.array([color("trees" + str(k)) for k in range(len(trees))])
    land = mix(table[low], color("grassLight"), np.full(u.shape, .0)) * (1 - (share - low))[..., None] + table[np.minimum(low + 1, len(trees) - 1)] * (share - low)[..., None]
    wash = .55 + .22 * soft(u, v, 13) + .10 * spots(u, v, 40, 40, 14)
    paper = old_paper(u, v, 15, .25)
    inside = step(0, 5, np.minimum(136 - np.abs(x), 124 - np.abs(y)) + 4 * spots(u, v, 6, 6, 16))
    paint = mix(paper, land, np.clip(wash, 0, 1) * inside)
    # Small trees, drawn as a round line with a trunk.
    random = np.random.default_rng(3)
    path, road = near_path(LAYOUT["path"], x, y), near_path(LAYOUT["road"], x, y)
    lake = np.hypot((x - LAYOUT["lake"]["x"]) / LAYOUT["lakeHalf"]["x"], (y - LAYOUT["lake"]["y"]) / LAYOUT["lakeHalf"]["y"])
    for _ in range(95):
        a, b = random.uniform(-124, 124), random.uniform(-112, 112)
        if near_path(LAYOUT["path"], np.array([a]), np.array([b]))[0] < 13 or np.hypot(a - LAYOUT["lake"]["x"], (b - LAYOUT["lake"]["y"]) * 1.3) < 32 or np.hypot(a + 10, b - 92) < 24:
            continue
        r = random.uniform(5.0, 7.5)
        far = np.hypot(x - a, y - b)
        paint = dab(paint, "grassDark", .30 * step(r + .6, r - .6, far) * step(.0, 1, (x - a) + (b - y) + 1))
        paint = dab(paint, "barkDark", .75 * np.maximum(line(far - r, 1.0), line(x - a, .9) * step(0, 1, b - r + .5 - y) * step(0, 1, y - b + r + 4)))
    water = step(1.03, .97, lake)
    paint = ink(paint, "waterShallow", .9 * water)
    paint = ink(paint, "barkDark", .8 * line(lake - 1, .05) + .30 * water * line(np.sin(y * 1.3 + np.sin(x * .3)), .18))
    river = near_path(LAYOUT["river"], x, y)
    paint = ink(ink(paint, "waterShallow", .9 * step(8.5, 7.5, river)), "barkDark", .8 * line(river - 8, 1.0))
    # The mountain in the north and the cliff in the west.
    for k in range(9):
        a, r = -132 + 33 * k, 15 + 6 * random.random()
        edge = y - (126 + np.maximum(r - np.abs(x - a) * 1.05, -30))
        body = step(.5, -.5, edge) * step(0, 1, y - 125)
        paint = ink(paint, "rock", .9 * body)
        paint = ink(paint, "foam", .9 * body * step(-6, -5, edge) * (r > 17))
        paint = ink(paint, "barkDark", .8 * line(edge, 1.0) * step(0, 1, y - 125))
    cliff = np.abs(x + 141)
    paint = ink(paint, "barkDark", .8 * line(cliff - 1, 1.2) + .55 * line(np.sin(y * .5), .25) * step(9, 8, np.abs(x + 146)) * step(-141, -142, x))
    # The path in dots, the road in two lines, and everything that matters.
    along = (np.arctan2(y, x + 400) * 400 + x * .0) + y * 0
    paint = ink(paint, "red", .95 * step(2.0, 1.2, path) * step(-.1, .2, np.sin(y * .62 + x * .30)))
    paint = ink(ink(paint, "dirtLight", .8 * step(4.5, 3.5, road)), "barkDark", .8 * line(road - 4, .9))
    cabin = LAYOUT["cabin"]
    a, b = x - cabin["x"], y - cabin["y"]
    wall = (np.abs(a) < 9) & (b > -6) & (b < 5)
    roof = (b >= 5) & (b < 15) & (np.abs(a) < 13 - (b - 5) * 1.25)
    paint = ink(ink(paint, "wood", 1.0 * wall), "cap", 1.0 * roof)
    paint = ink(paint, "barkDark", .95 * ((np.abs(a) < 2.4) & (b > -6) & (b < 2)))
    far = np.maximum(np.maximum(np.abs(a) - 9, -6 - b), b - 5)
    paint = ink(paint, "barkDark", .9 * line(far, .9) * (b < 5) + .9 * line(np.abs(a) - 13 + (b - 5) * 1.25, 1.2) * (b >= 4.5) * (b < 15.6))
    paint = ink(paint, "red", .9 * line(np.hypot(a, b - 3) - 22 - 1.5 * np.sin(np.arctan2(b - 3, a) * 2), 1.3))
    van = LAYOUT["van"]
    a, b = x - van["x"], y - van["y"]
    body = (np.abs(a) < 9) & (b > -3.5) & (b < 5) & ~((a > 5) & (b > 2))
    paint = ink(ink(paint, "vanCopper", 1.0 * body), "petal", 1.0 * body * (np.abs(b - .2) < 1))
    for k in (-5, 5):
        paint = ink(paint, "barkDark", 1.0 * (np.hypot(a - k, b + 4) < 2.8))
    # Four folds, and a ring that a cup of coffee left.
    folds = np.maximum(line(u - .5, .004), line(v - .5, .004))
    paint = ink(ink(paint, "foam", .45 * folds), "barkDark", .20 * np.maximum(line(u - .508, .006), line(v - .492, .006)))
    paint = ink(paint, "dirtDark", .38 * line(np.hypot(u - .84, v - .16) - .075, .006) * (.6 + .5 * spots(u, v, 7, 7, 18)))
    return paint, -1.6 * folds


def pages(u, v):
    """The edges of many pages with photos between them, or a sheet if it is seen from the front."""
    lines = .5 + .5 * np.sin(v * 2 * np.pi * 30 + 2 * spots(u, v, 3, 9, 21))
    paint = dab(np.broadcast_to(color("cream"), (*u.shape, 3)), "tan", .15 + .45 * (1 - lines) + .2 * soft(u, v, 22))
    return dab(paint, "barkLight", .35 * step(.9, 1, 1 - lines)), .7 * lines


def rug(u, v):
    """Wool in stripes and zigzags, like the ribbons of the van."""
    paint = np.broadcast_to(color("cream"), (*u.shape, 3))
    names = ("couch", "cream", "petal", "enamel", "cap", "couchDark", "cap", "enamel", "petal", "cream", "couch")
    zig = .022 * (np.abs((v * 9) % 1 - .5) * 4 - 1)
    for k, name in enumerate(names):
        low, high = k / len(names), (k + 1) / len(names)
        a = u + (zig if k % 2 else 0) - .0
        paint = mix(paint, color(name), step(low - .002, low + .002, a) * np.where(k < len(names) - 1, 1, 1))
    knots = (.5 + .5 * np.cos(u * 2 * np.pi * 128)) * (.5 + .5 * np.cos(v * 2 * np.pi * 64 + np.pi * (np.floor(u * 128) % 2)))
    paint = dab(paint, "barkDark", .30 * (1 - knots) + .20 * np.clip(soft(u, v, 25), 0, 1))
    paint = dab(paint, "foam", .18 * knots)
    fringe = step(.045, .04, np.minimum(u, 1 - u))
    paint = np.where(fringe[..., None] > .5, dab(np.broadcast_to(color("cream"), paint.shape), "barkLight", .8 * (np.cos(v * 2 * np.pi * 40) < -.1)), paint)
    return paint, .8 * knots


def moon(u, v, shape):
    """A poster: he walks in front of the moon."""
    y = v * 1.5
    grain = spots(u, v, 70, 100, 31)
    paint = mix(color("couchDark"), color("couch"), step(.2, 1.3, y + .04 * grain))
    far = np.hypot(u - .5, y - .88)
    paint = dab(paint, "couchLight", .45 * step(.50, .35, far))
    disc = step(.335, .328, far)
    paint = mix(paint, color("cream"), disc)
    for a, b, r in ((.40, 1.02, .05), (.62, .80, .035), (.56, 1.06, .028), (.36, .78, .03)):
        paint = dab(paint, "tan", .8 * disc * step(r, r - .008, np.hypot(u - a, y - b)))
    stars = step(.90, .94, spots(u, v, 40, 60, 33)) * step(.36, .40, far) * (y > .6)
    paint = dab(paint, "cream", stars)
    for k, (name, high) in enumerate((("trees12", .46), ("couchDark", .36), ("barkDark", .24))):
        ridge = high + .035 * spots(u, v * 0 + .3, 4, 1, 34 + k) + .055 * np.abs(((u * (9 + 3 * k) + k * .3) % 1) - .5) * 2 * (k > 0)
        paint = mix(paint, color(name), step(.003, -.003, y - ridge))
    body = stamp(shape, u, y, .21, .225, .58, .58)
    paint = mix(paint, color("barkDark") * .7, step(.4, .6, body))
    border = np.minimum.reduce([u, 1 - u, y, 1.5 - y])
    paint = mix(paint, color("cream"), step(.047, .043, border))
    return dab(paint, "tan", .16 * soft(u, v, 37) + .12 * grain), .1 * grain


def foot(u, v):
    """A poster: the one foot that everybody looks for, with rays."""
    y = v * 1.5
    grain = spots(u, v, 70, 100, 41)
    angle, far = np.arctan2(y - .72, u - .5), np.hypot(u - .5, y - .72)
    paint = mix(color("petal"), color("enamel"), step(-.08, .08, np.cos(angle * 14)))
    paint = mix(paint, color("cap"), step(.50, .95, far) * .75)
    ring = step(.385, .375, far)
    paint = mix(paint, color("cream"), ring)
    a, b = u - .5, y - .70
    print_ = np.minimum(np.hypot((a + .012) / .088, (b + .145) / .100), np.hypot((a - .006) / .118, (b - .035) / .125))
    for k in range(5):
        r = .040 - .0042 * k
        print_ = np.minimum(print_, np.hypot((a + .112 - .057 * k) / r, (b - .205 + .006 * k * k) / (r * 1.18)))
    paint = mix(paint, color("barkDark"), step(1.05, .97, print_ + .03 * grain))
    border = np.minimum.reduce([u, 1 - u, y, 1.5 - y])
    paint = mix(paint, color("cream"), step(.047, .043, border))
    # A strip of film below.
    film = step(.008, .0, np.abs(y - .17) - .060) * step(.05, .06, border)
    holes = (np.abs(np.abs(y - .17) - .046) < .009) & (((u * 16) % 1) < .5)
    frames = (np.abs(y - .17) < .030) & (((u * 5.2) % 1) > .10)
    paint = mix(paint, color("barkDark"), film)
    paint = np.where((film > .5)[..., None] & (holes | frames)[..., None], color("tan"), paint)
    return dab(paint, "tan", .20 * soft(u, v, 43) + .12 * grain), .1 * grain


def album(main, light, dark, seed):
    def paint_(u, v):
        """A leather cover with a round label, where there is a foot, and metal corners."""
        paint, height = plain(u, v, main, light, dark, seed, .45)
        grain = spots(u, v, 50, 50, seed + 5)
        paint = dab(paint, dark, .22 * np.clip(grain, 0, 1))
        border = np.minimum.reduce([u, 1 - u, v, 1 - v])
        paint = dab(paint, "petal", .75 * line(border - .09, .007))
        back = step(.15, .14, u)
        paint = dab(paint, dark, .55 * back + .6 * line(u - .15, .012))
        corner = np.minimum(1 - u, np.minimum(v, 1 - v)) + np.maximum(1 - u, np.minimum(v, 1 - v)) < .16
        paint = np.where(corner[..., None], mix(color("honey"), color("petal"), np.clip(.5 + grain, 0, 1)), paint)
        a, b = u - .57, v - .5
        far = np.hypot(a, b)
        paint = mix(paint, color("cream"), step(.205, .195, far))
        paint = dab(paint, "petal", .8 * line(far - .175, .006))
        print_ = np.minimum(np.hypot((a + .004) / .042, (b + .060) / .048), np.hypot((a - .003) / .056, (b - .020) / .058))
        for k in range(5):
            r = .020 - .0021 * k
            print_ = np.minimum(print_, np.hypot((a + .054 - .027 * k) / r, (b - .102 + .003 * k * k) / (r * 1.15)))
        return mix(paint, color("barkDark"), step(1.06, .96, print_)), height + .3 * grain - .6 * line(u - .15, .012)
    return paint_


def shade(u, v):
    """Enamel of a lamp, yellow outside and worn at its edge. v goes down."""
    paint, height = plain(u, v, "petal", "foam", "honey", 51, .35)
    chips = step(.55, .65, spots(u, v, 26, 12, 53)) * step(.75, .95, v)
    paint = dab(paint, "foam", .5 * line(u - .3, .04) + .25 * line(u - .78, .03))
    paint = dab(paint, "barkDark", .8 * chips)
    return dab(paint, "metalDark", .8 * step(.965, .98, v)), height - .6 * chips


def film(u, v):
    """A small box with film, in the colors of the van."""
    paint = np.broadcast_to(color("petal"), (*u.shape, 3))
    for k, name in enumerate(("enamel", "cap", "barkDark")):
        paint = mix(paint, color(name), step(.012, -.012, v + u * .35 - .62 + k * .15))
    a, b = u - .66, v - .72
    paint = mix(paint, color("cream"), step(.17, .16, np.hypot(a, b)))
    paint = mix(paint, color("barkDark"), step(.115, .105, np.hypot(a, b)) * step(.045, .055, np.hypot(a, b)))
    edge = np.minimum.reduce([u, 1 - u, v, 1 - v])
    return dab(paint, "tan", .5 * step(.05, .0, edge) + .2 * np.clip(soft(u, v, 55), 0, 1)), .2 * spots(u, v, 9, 9, 56)


def bulb(u, v):
    paint = mix(color("foam"), color("petal"), step(.15, .75, np.hypot(u - .5, v - .5) * 1.6))
    return paint, np.zeros_like(u)


def curtain(u, v):
    """Thick red cloth, because behind it the photos see the light for the first time."""
    fold = np.sin(u * 2 * np.pi * 6 + .8 * spots(u, v * .5, 3, 2, 61))
    weave = spots(u, v, 64, 64, 62)
    paint = np.broadcast_to(color("cap"), (*u.shape, 3))
    paint = dab(paint, "enamel", .34 * np.clip(fold, 0, 1) + .08 * weave)
    paint = dab(paint, "barkDark", .48 * np.clip(-fold, 0, 1) + .10 * np.clip(-weave, 0, 1) + .22 * step(.2, .0, v))
    return paint, 1.6 * fold + .2 * weave


def print_(u, v):
    """Four photos that dry on a string. They are only of trees, and one thumb."""
    a, b = (u * 2) % 1, (v * 2) % 1
    which = (u > .5) * 1 + (v > .5) * 2
    paint = old_paper(a, b, 71, .15)
    within = step(.09, .10, a) * step(.91, .90, a) * step(.22, .23, b) * step(.93, .92, b)
    t = (b - .22) / .70
    view = mix(color("horizon"), color("foam"), step(.9, .2, t))
    for k, name in enumerate(("couchLight", "couch", "grassDark")):
        high = .62 - .18 * k + .10 * spots(a + which * 1.7, a * 0 + .2, 3, 1, 72 + k) + .10 * np.abs(((a * (6 - k) + which * .37) % 1) - .5)
        view = mix(view, color(name), step(.01, -.01, t - high))
    thumb = np.hypot((a - .92) / .34, (b - .30) / .30)
    view = np.where(((which == 1) & (thumb < 1))[..., None], mix(color("biscuit"), color("tan"), np.clip(1.4 - thumb, 0, 1)), view)
    # And something brown that left the picture too soon.
    blur = np.exp(-(((a - .84) / .07) ** 2 + ((t - .42) / .26) ** 2) * 1.2)
    view = np.where((which == 2)[..., None], mix(view, color("bark"), np.clip(1.6 * blur, 0, 1)), view)
    return mix(paint, view, within), .2 * within


def main():
    PALETTE.update({"trees" + str(k): one for k, one in enumerate(PALETTE["trees"])})
    size = sheets.STUDIO_SIZE
    paint, height = np.tile(color("wood"), (size, size, 1)), np.zeros((size, size))
    shape = walker()
    painters = {"cork": cork, "map": forest_map, "pages": pages, "rug": rug, "moon": lambda u, v: moon(u, v, shape), "foot": foot,
                "album": album("couch", "couchLight", "couchDark", 45), "albumRed": album("cap", "enamel", "red", 48), "shade": shade, "film": film, "bulb": bulb,
                "curtain": curtain, "print": print_}
    for name, (x, y, wide, tall) in sheets.STUDIO.items():
        block = np.s_[y:y + tall, x:x + wide]
        paint[block], height[block] = painters[name](*grid(wide, tall))
    save("Autumn_Studio", paint)
    save("Autumn_Studio_Normal", normals(height, .9), False)


if __name__ == "__main__":
    main()
