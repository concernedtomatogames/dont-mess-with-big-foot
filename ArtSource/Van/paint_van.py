"""Paints Autumn_Van and its normal map. The side, the top, the front and the back of the van are four pictures of the whole thing,
in meters, so the paint knows where everything is: seams, windows, the landscape on its side, and the dust of the road.

Run headless from the repository root, after draw_walker.py and draw_plate.py, and then build_van.py:
  blender -b --factory-startup -P ArtSource/Van/paint_van.py
"""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
import shape  # noqa: E402
from paint_textures import PALETTE, color, grid, mix, noise, normals, save, step  # noqa: E402


def lumps(a, b, along, across, seed):
    """Noise with this many lumps in a meter."""
    return noise(a / 8 + .5, b / 8 + .5, max(round(8 * along), 1), max(round(8 * across), 1), seed)


def dab(paint, name, share):
    return mix(paint, color(name) if isinstance(name, str) else name, np.clip(share, 0, 1))


def line(distance, wide):
    return np.exp(-(distance / wide) ** 2)


def inside(points, a, b):
    """How far each pixel is inside a polygon: positive inside, in meters."""
    far, odd = np.full(a.shape, 1e9), np.zeros(a.shape, bool)
    for (x0, y0), (x1, y1) in zip(points, points[1:] + points[:1]):
        t = np.clip(((a - x0) * (x1 - x0) + (b - y0) * (y1 - y0)) / ((x1 - x0) ** 2 + (y1 - y0) ** 2), 0, 1)
        far = np.minimum(far, np.hypot(a - x0 - t * (x1 - x0), b - y0 - t * (y1 - y0)))
        if y0 != y1:
            odd ^= ((y0 > b) != (y1 > b)) & (a < (x1 - x0) * (b - y0) / (y1 - y0) + x0)
    return np.where(odd, far, -far)


def alpha(name):
    image = bpy.data.images.load(os.path.join(HERE, name))
    wide, tall = image.size
    pixels = np.empty(wide * tall * 4, np.float32)
    image.pixels.foreach_get(pixels)
    return pixels.reshape(tall, wide, 4)


def stamp(picture, a, b, left, low, wide, tall):
    """The picture on a place, 0 around it."""
    rows, columns = picture.shape
    x, y = (a - left) / wide * columns, (b - low) / tall * rows
    i, j = np.clip(x.astype(int), 0, columns - 1), np.clip(y.astype(int), 0, rows - 1)
    return np.where((x >= 0) & (x < columns) & (y >= 0) & (y < rows), picture[j, i], 0)


# ---------------------------------------------------------------- the coat

def coat(a, y, seed):
    """Copper paint under fifty years of sun. a runs along any side of the van and y up."""
    patch = .6 * lumps(a, y, .8, 1.1, seed) + .4 * lumps(a, y, 3, 3.5, seed + 1)
    brush = lumps(a, y + .02 * lumps(a, y, 2, 2, seed + 2), 1.6, 20, seed + 3)
    paint = np.broadcast_to(color("vanCopper"), (*a.shape, 3))
    paint = dab(paint, "enamel", .22 + .26 * patch + .12 * brush + .22 * step(1.5, 2.15, y))
    paint = dab(paint, "red", .30 * np.clip(-patch, 0, 1) - .10 * brush + .30 * step(1.2, .55, y))
    return paint, .10 * patch + .06 * brush


def age(paint, height, a, y, seed, dusty=.95):
    """Dust from the road below, chips and a little rust where the water stays."""
    splash = lumps(a, y, 2.2, 1.6, seed + 11) * .16 + lumps(a, y, 9, 8, seed + 12) * .08 + lumps(a, y, 26, 24, seed + 13) * .04
    paint = dab(paint, "dirtDark", .72 * step(dusty, .46, y + splash))
    paint = dab(paint, "dirtLight", .38 * step(dusty - .12, .44, y + 1.5 * splash) * (.6 + .4 * lumps(a, y, 30, 30, seed + 14)))
    drops = step(.66, .72, lumps(a, y, 17, 15, seed + 15)) * step(1.15, .70, y)
    paint = dab(paint, "dirtDark", .50 * drops)
    chips = step(.80, .84, lumps(a, y, 12, 11, seed + 16) + .25 * lumps(a, y, 40, 40, seed + 17)) * step(1.5, .7, y)
    paint = dab(paint, "dirtLight", .30 * np.exp(-((lumps(a, y, 12, 11, seed + 16) + .25 * lumps(a, y, 40, 40, seed + 17) - .78) / .03) ** 2) * step(1.5, .7, y))
    return dab(paint, mix(color("barkDark"), color("copper"), np.full(a.shape, .35)), .9 * chips), height - .6 * chips


def seam(paint, height, distance, strength=1.0):
    """The gap around a door, with light on its edge."""
    paint = dab(paint, "barkDark", .85 * strength * line(distance, .007))
    paint = dab(paint, "barkDark", .25 * strength * line(distance, .028))
    paint = dab(paint, "tan", .45 * strength * line(distance - .013, .006))
    return paint, height - 1.6 * strength * line(distance, .008)


def glass(paint, height, depth, a, b, slant=.55, dark=.0):
    """A window seen from outside: a dark room, the sky in it, and a black rubber frame. depth is positive in the window."""
    there = step(-.030, -.024, depth)
    paint = dab(paint, "barkDark", .30 * line(depth + .034, .016))
    frame = dab(np.broadcast_to(color("vanBlack"), paint.shape), "metalDark", .55 * line(depth + .016, .006))
    low, high = b[depth > 0].min(), b[depth > 0].max()
    t = np.clip((b - low) / (high - low), 0, 1)
    view = mix(color("vanGlass"), color("screen"), np.clip(.10 + .55 * t + .15 * lumps(a, b, 2, 2, 91) - dark, 0, 1))
    way = a * slant + b * .55
    wave = way / .34 + .03 * lumps(a, b, 3, 3, 92)
    shine = np.maximum(step(.0, .03, wave % 1.7 - .30) * step(.62, .59, wave % 1.7), .7 * step(.0, .03, wave % 1.7 - .72) * step(.84, .81, wave % 1.7))
    view = dab(view, "horizon", .42 * shine + .22 * step(.55, 1, t))
    view = dab(view, "foam", .25 * shine * t)
    view = dab(view, "barkDark", .45 * line(depth, .035))
    paint = np.where((depth > 0)[..., None], view, mix(paint, frame, there))
    return paint, np.where(depth > 0, 0, height * (1 - there) + 1.0 * there)


# ---------------------------------------------------------------- the landscape on its side

def stripes(z, y):
    """Four ribbons go along the van and up at its end. Returns how far under the first one each place is."""
    middle, high, radius = shape.BEND
    along = high - radius - y
    around = np.hypot(z - middle, y - high) - radius
    up = (middle - radius) - z
    return np.where(z > middle, along, np.where(y < high, around, up))


def landscape(paint, height, z, y, walker):
    """An evening in the forest, sprayed on by somebody with a lot of patience. Its edges fade into the copper."""
    off = stripes(z, y)
    soft = .10 * lumps(z, y, 1.6, 1.9, 31) + .05 * lumps(z, y, 6, 6, 32)
    there = step(.0, .06, -off - .015) * step(1.02, .62, z + soft * 1.6) * step(2.10, 1.97, y + .5 * soft)
    low, top = 1.16, 2.06
    t = np.clip((y - low) / (top - low), 0, 1)
    sun = np.hypot(z - shape.SUN[0], y - shape.SUN[1])
    sky = mix(color("petal"), color("honey"), step(.34, .52, t))
    sky = mix(sky, color("enamel"), step(.50, .68, t + .03 * lumps(z, y, 2, 9, 33)))
    sky = mix(sky, color("cap"), step(.66, .84, t + .03 * lumps(z, y, 2, 9, 34)))
    sky = mix(sky, color("berry"), .75 * step(.82, 1.0, t))
    # Rays, and the disc cut by thin clouds.
    angle = np.arctan2(y - shape.SUN[1], z - shape.SUN[0])
    sky = dab(sky, "petal", .30 * step(-.1, .1, np.cos(angle * 16)) * step(1.5, .3, sun))
    disc = step(.345, .335, sun)
    bars = step(-.2, .1, np.cos((y - 1.42) * 2 * np.pi / .085) + 1.5 * (y - 1.50) / .3)
    sky = mix(sky, mix(color("cream"), color("petal"), .45 * step(.0, .34, sun)), disc * np.clip(bars, 0, 1))

    def ridge(high, size, rough, seed):
        x = z + 20
        return high + size * lumps(x, x * 0 + .3, 1.0, 1, seed) + rough * lumps(x, x * 0 + .6, 5, 1, seed + 1) + rough * .4 * lumps(x, x * 0 + .8, 17, 1, seed + 2)

    def below(level, wide=.004):
        return step(-wide, wide, level - y)

    far = ridge(1.56, .15, .030, 41)
    sky = mix(sky, mix(color("trees13"), color("berry"), np.clip((far - y) / .25, 0, 1)), below(far))
    snow = below(far) * step(.075, .05, far - y + .02 * lumps(z, y, 14, 9, 44)) * step(1.60, 1.64, far)
    sky = mix(sky, color("foam"), .85 * snow)
    near = ridge(1.42, .08, .018, 46)
    sky = mix(sky, mix(color("couch"), color("trees12"), np.clip((y - 1.25) / .2, 0, 1) * .6), below(near))

    # Pines, each one a few hanging branches.
    random = np.random.default_rng(8)
    for row, (ground, size, name) in enumerate(((1.30, .25, "couch"), (1.23, .33, "couchDark"))):
        for k in range(26 if row == 0 else 17):
            at = -2.3 + 3.3 * (k + random.uniform(.1, .9)) / (26 if row == 0 else 17)
            tall = size * random.uniform(.65, 1.15)
            if row and abs(at - shape.WALKER[0]) < .36:
                continue
            share = np.clip((ground + tall - y) / tall, 0, 1)
            teeth = share * .24 * tall * (1.25 - .55 * ((share * 5.5) % 1 < .5) * (1 - (share * 5.5) % 1)) + .004 * lumps(z, y, 50, 50, 60 + k)
            tree = step(.004, -.004, np.abs(z - at) - teeth) * (y < ground + tall)
            sky = mix(sky, color(name) * (.92 + .16 * random.random()), tree)
    hill = ridge(1.245, .025, .012, 51)
    sky = mix(sky, mix(color("grassDark"), color("couchDark"), .5 + .5 * lumps(z, y, 9, 12, 52)), below(hill))
    size = shape.WALKER[2]
    body = stamp(walker, z, y, shape.WALKER[0] - size / 2, shape.WALKER[1], size, size)
    glow = sum(np.roll(body, (a, b), (0, 1)) for a, b in ((4, 4), (4, -4), (5, 0), (3, 6), (3, -6))) / 5
    sky = dab(sky, "petal", .9 * np.clip(glow - body, 0, 1) * (y > hill + .05))
    sky = mix(sky, color("barkDark") * .75, step(.35, .65, body))
    grain = .5 + .5 * lumps(z, y, 42, 42, 55)
    sky = dab(sky, "barkDark", .10 * grain)
    return mix(paint, sky, there), height * (1 - .7 * there)


def ribbons(paint, height, z, y):
    off = stripes(z, y)
    for number, name in enumerate(("cream", "petal", "enamel", "cap")):
        wide, gap = shape.STRIPE, .010
        start = number * (wide + gap)
        there = step(start - .003, start + .003, off) * step(start + wide + .003, start + wide - .003, off) * step(shape.STRIPES_FROM - .02 * number, shape.STRIPES_FROM - .03 - .02 * number, z)
        worn = step(.50, .75, lumps(z, y, 7, 11, 71) + .5 * lumps(z, y, 28, 28, 72))
        tone = mix(color(name), color("tan"), np.clip(.16 + .25 * lumps(z, y, 2, 9, 73 + number), 0, 1))
        paint = mix(paint, tone, there * (1 - .8 * worn))
        height = height + .25 * there
    return paint, height


# ---------------------------------------------------------------- the four pictures

def side(z, y, walker):
    paint, height = coat(z, y, 1)
    paint, height = landscape(paint, height, z, y, walker)
    paint, height = ribbons(paint, height, z, y)
    # A fold of the metal along the whole van.
    for at in (.70,):
        paint = dab(dab(paint, "tan", .40 * line(y - at - .012, .008)), "barkDark", .45 * line(y - at + .006, .012))
        height = height + 1.2 * line(y - at - .006, .012)
    paint, height = seam(paint, height, inside(shape.DOOR, z, y))
    paint, height = seam(paint, height, inside(shape.CARGO, z, y), .8)
    # The rain gutter under the roof.
    gutter = y - 2.075
    paint = dab(dab(paint, "barkDark", .55 * line(gutter + .012, .010)), "tan", .55 * line(gutter - .004, .007))
    # The cap of the tank and the handles leave stains under them.
    cap = np.hypot(z + 2.18, y - .86)
    paint = dab(paint, "barkDark", .75 * line(cap - .062, .006) + .30 * step(.02, .0, np.abs(z + 2.18) - .03) * step(.60, .84, y) * (y < .80))
    paint = dab(paint, "tan", .4 * line(cap - .052, .006))
    for arch in shape.WHEELS:
        # Dirt thrown by the wheels.
        far = np.hypot(z - arch, y - shape.AXLE)
        paint = dab(paint, "dirtDark", .55 * step(.78, .54, far + .08 * lumps(z, y, 5, 5, 75)))
    paint, height = age(paint, height, z, y, 1)
    for window in (shape.SIDE_WINDOW, shape.PORTHOLE):
        paint, height = glass(paint, height, inside(window, z, y), z, y)
    bar = np.abs(z - shape.VENT - .28 * (1.96 - y) * 0)
    there = inside(shape.SIDE_WINDOW, z, y) > 0
    paint = np.where((there & (bar < .018))[..., None], mix(color("vanBlack"), color("metal"), step(.018, .004, bar) * .7), paint)
    shade = .34 * step(.62, .38, y) + .16 * step(.10, .0, 2.075 - y) * (y < 2.07)
    return dab(paint, "barkDark", shade), height


def front(x, y, _):
    paint, height = coat(x + 3, y, 2)
    wide = np.abs(x)
    paint, height = age(paint, height, x + 3, y, 2)
    # The lip of the black hood comes down to the grille.
    hood = step(.74, .73, wide + .02 * (1.2 - y)) * step(1.105, 1.115, y) * step(1.42, 1.41, y)
    paint = mix(paint, dab(np.broadcast_to(color("vanBlack"), paint.shape), "metalDark", .25 + .3 * lumps(x, y, 3, 9, 81) + .3 * step(1.16, 1.2, y)), hood)
    height = height * (1 - hood)
    # The grille: thin slats in the dark.
    depth = inside(shape.GRILLE, x, y)
    slat = (y - .70) / .030 % 1
    bars = mix(color("vanBlack") * .8, color("metalDark"), np.clip(1.3 - np.abs(slat - .5) * 4.5, 0, 1))
    bars = dab(bars, "metal", .55 * line(slat - .68, .12))
    bars = dab(bars, "dirtDark", .35 * step(.25, .7, lumps(x, y, 3, 6, 82)))
    bars = dab(bars, "vanBlack", .8 * line(depth, .03))
    paint = np.where((depth > 0)[..., None], bars, dab(paint, "barkDark", .6 * line(depth, .02)))
    height = np.where(depth > 0, 1.2 * np.clip(1 - np.abs(slat - .5) * 3, 0, 1), height)
    # Somebody drives this: a wheel, two seats and a small tree that smells of pine.
    depth = inside(shape.WINDSHIELD, x, y)
    paint, height = glass(paint, height, depth, x * .9, y, .35, .05)
    within = depth > .0
    wheel = np.hypot((x - .42) / .20, (y - 1.50) / .15)
    dark = np.maximum(.75 * line(wheel - 1, .10), .55 * step(1.0, .9, np.hypot((wide - .42) / .17, (y - 1.56) / .30) ** 2) * (y > 1.5))
    paint = np.where(within[..., None], dab(paint, "vanBlack", dark + .5 * step(1.53, 1.50, y)), paint)
    share = np.clip((1.92 - y) / .15, 0, 1)
    pine = (np.abs(x + .02) < .055 * share * (1.2 - .6 * ((share * 3) % 1 < .35))) & (y > 1.77) & (y < 1.92)
    paint = np.where((within & pine)[..., None], color("leaf"), paint)
    paint = np.where((within & (np.abs(x + .02) < .004) & (y > 1.90))[..., None], color("cream"), paint)
    # The split of the two panes, like in the sixties.
    paint = np.where((within & (wide < .016))[..., None], mix(color("vanBlack"), color("metal"), .6 * step(.016, .003, wide)), paint)
    shade = .45 * step(.20, .0, 2.06 - y) * (y > 1.5) + .40 * step(.62, .42, y)
    return dab(paint, "barkDark", shade), height


def back(x, y, walker):
    paint, height = coat(x + 6, y, 3)
    wide = np.abs(x)
    # The ribbons of both sides meet here, over the plate.
    for number, name in enumerate(("cream", "petal", "enamel", "cap")):
        start = shape.BEND[1] - shape.BEND[2] - number * (shape.STRIPE + .010)
        there = step(start + .003, start - .003, y) * step(start - shape.STRIPE - .003, start - shape.STRIPE + .003, y)
        paint = mix(paint, mix(color(name), color("tan"), np.clip(.16 + .25 * lumps(x, y, 3, 9, 83), 0, 1)), there * (1 - .8 * step(.5, .75, lumps(x, y, 7, 11, 84))))
    paint, height = seam(paint, height, inside([(-.84, .60), (.84, .60), (.80, 2.03), (-.80, 2.03)], x, y))
    paint, height = seam(paint, height, wide)
    paint, height = age(paint, height, x + 6, y, 3, 1.10)
    for window in shape.BACK_WINDOWS:
        paint, height = glass(paint, height, inside(window, x, y), x, y)
    # Hinges.
    for high in (.95, 1.36, 1.86):
        hinge = step(.006, .0, np.abs(wide - .845) - .034) * step(.006, .0, np.abs(y - high) - .035)
        paint = mix(paint, mix(color("metalDark"), color("metal"), .5 + .5 * lumps(x, y, 20, 20, 85)), hinge)
        height = height + hinge
    # A round sticker with his foot.
    at = (-.47, 1.06)
    far = np.hypot(x - at[0], y - at[1])
    paper = step(.112, .108, far)
    paint = mix(paint, mix(color("cream"), color("couch"), step(.088, .092, far)), paper)
    a, b = x - at[0], y - at[1]
    foot = np.minimum(np.hypot(a / .030, (b + .035) / .034), np.hypot(a / .040, (b - .012) / .038))
    for k in range(5):
        foot = np.minimum(foot, np.hypot((a + .036 - .018 * k) / (.0125 - .0012 * k), (b - .058 + .004 * k) / (.015 - .0012 * k)))
    paint = mix(paint, color("barkDark"), step(1.08, .95, foot))
    shade = .40 * step(.62, .42, y) + .20 * step(2.0, 2.1, y)
    return dab(paint, "barkDark", shade), height


def top(z, x, _):
    """The roof and the hood, from above. Both halves are the same."""
    paint, height = coat(z, 1.9 + x * .2, 4)
    dust = step(-.2, .6, .6 * lumps(z, x, 1.3, 1.5, 86) + .4 * lumps(z, x, 6, 6, 87))
    paint = dab(paint, "dirtLight", .30 * dust)
    for at in (-1.9, -1.25, -.6, .05, .7):
        # Ribs pressed into the metal.
        rib = np.where(x < .68, np.abs(z - at), np.hypot(z - at, x - .68))
        paint = dab(dab(paint, "tan", .30 * line(rib - .012, .010)), "barkDark", .32 * line(rib - .034, .012))
        height = height + 1.4 * step(.040, .015, rib)
    spot = step(.66, .74, lumps(z, x, 5, 5, 88) + .3 * lumps(z, x, 18, 18, 89))
    paint = dab(paint, mix(color("barkDark"), color("copper"), np.full(z.shape, .4)), .55 * spot * (z < 1.6))
    hood = step(.73, .72, x + .05 * (2.9 - z)) * step(2.245, 2.255, z)
    black = dab(np.broadcast_to(color("vanBlack"), paint.shape), "metalDark", .30 + .35 * lumps(z, x, 1.6, 6, 78) + .15 * lumps(z, x, 9, 30, 79))
    black = dab(black, "dirtDark", .30 * dust)
    paint = mix(paint, black, hood)
    paint = dab(paint, "barkDark", .6 * line(x - .725 + .05 * (2.9 - z), .008) * (z > 2.24))
    # The slots of the heater under the windshield.
    slot = (np.abs(z - 2.16) < .050) & (x > .06) & (x < .70)
    bars = (np.abs(((z - 2.16) / .025 + .5) % 1 - .5) < .24) & ((x - .06) % .16 < .135)
    paint = np.where((slot & bars)[..., None], color("vanBlack"), dab(paint, "tan", .25 * slot))
    return paint, np.where(slot & bars, -1.5, height)


# ---------------------------------------------------------------- the small patches

def wheel(u, v):
    """A tire with raised white letters that nobody can read any more, and a chrome rim with five spokes."""
    x, y = 2 * u - 1, 2 * v - 1
    far, angle = np.hypot(x, y), np.arctan2(y, x)
    grain = noise(u, v, 30, 30, 101)
    rubber = dab(np.broadcast_to(color("vanBlack"), (*u.shape, 3)), "metalDark", .22 + .14 * grain)
    rubber = dab(rubber, "dirtDark", .50 * step(.74, 1.0, far) + .22 * noise(u, v, 6, 6, 102))
    rubber = dab(rubber, "vanBlack", .7 * line(far - .90, .012) + .7 * line(far - .70, .012))
    letters = step(.825, .815, far) * step(.765, .775, far) * step(-.1, .2, np.cos(angle * 26) + .5 * np.cos(angle * 61)) * step(-.15, .1, np.sin(angle * 2))
    rubber = dab(rubber, "cream", .62 * letters)
    shine = .5 + .5 * np.sin(angle * 2 + .7)
    steel = mix(color("metalDark"), color("foam"), np.clip(.25 + .65 * shine * step(.35, .66, far) + .12 * grain, 0, 1))
    steel = dab(steel, "horizon", .30 * step(.3, .9, np.sin(angle - .5)))
    fifth = (angle / (2 * np.pi) * 5 + .25) % 1 - .5
    hole = step(.055, .085, np.abs(fifth) * 2 * np.pi / 5 * far - .035) * step(.215, .25, far) * step(.545, .515, far)
    rim = dab(steel, "vanBlack", .93 * hole)
    rim = dab(rim, "foam", .55 * np.exp(-((np.abs(fifth) * 2 * np.pi / 5 * far - .085) / .012) ** 2) * step(.25, .3, far) * step(.53, .5, far))
    rim = dab(rim, "barkDark", .6 * line(far - .575, .012) + .5 * line(far - .20, .012))
    for k in range(5):
        a = (k + .5) * 2 * np.pi / 5 + .31
        rim = dab(rim, "vanBlack", .8 * step(.032, .024, np.hypot(x - .145 * np.cos(a), y - .145 * np.sin(a))))
    rim = dab(rim, "cap", .9 * step(.085, .075, far))
    rim = dab(rim, "dirtDark", .25 * step(.0, .5, noise(u, v, 7, 7, 103)))
    return mix(rim, rubber, step(.655, .665, far)), .5 * step(.655, .69, far) - 1.0 * hole * step(.665, .655, far) + .5 * letters


def headlight(u, v):
    x, y = 2 * u - 1, 2 * v - 1
    far = np.hypot(x, y)
    paint = mix(color("foam"), color("horizon"), np.clip(.35 + .5 * y * -1 + .2 * noise(u, v, 5, 5, 105), 0, 1))
    lines = np.exp(-(np.cos(x * 2 * np.pi * 4.5) / .22) ** 2)
    paint = dab(paint, "metal", .45 * lines * step(.85, .7, far))
    paint = dab(paint, "petal", .40 * step(.45, .1, far))
    paint = dab(paint, "foam", .9 * step(.20, .13, np.hypot((x + .35) / 1.3, y - .38)))
    return dab(paint, "metalDark", .9 * step(.84, .93, far)), .4 * lines


def chrome(u, v):
    """Hand-painted chrome: the sky above, a dark horizon in the middle, and the dirt road below."""
    bend = v + .03 * noise(u, v, 7, 2, 107) + .010 * noise(u, v, 30, 4, 108)
    paint = mix(.55 * color("horizon") + .45 * color("metal"), color("foam"), step(.62, .86, bend))
    paint = mix(paint, color("foam"), step(.62, .56, bend) * step(.50, .55, bend))
    paint = mix(paint, color("metalDark"), step(.53, .50, bend))
    paint = mix(paint, mix(color("dirtLight"), color("metal"), .45), step(.42, .26, bend))
    paint = mix(paint, color("foam"), .6 * step(.12, .02, bend))
    rust = step(.58, .66, .8 * noise(u, v, 22, 9, 109) + .4 * noise(u, v, 60, 26, 110))
    return dab(paint, "copper", .6 * rust), -.4 * rust + .1 * noise(u, v, 9, 3, 107)


def pipe(u, v):
    """The exhaust along the side, blue where it gets hot, with a row of holes."""
    # It starts above, and is the same on both sides.
    v = np.abs(2 * v - 1)
    paint, height = chrome(u, v)
    paint = dab(paint, "berry", .30 * step(.35, .0, u))
    paint = dab(paint, "straw", .35 * np.exp(-((u - .38) / .09) ** 2))
    x = (u * 22 % 1 - .5) * 1.0
    hole = step(.34, .26, np.hypot(x, (v - .5) * 1.5)) * step(.52, .53, u) * step(.94, .93, u)
    return dab(paint, "vanBlack", .9 * hole), height - hole


def plate(u, v, numbers):
    border = np.minimum.reduce([u * 2, (1 - u) * 2, v, 1 - v]) + .0
    paint = dab(np.broadcast_to(color("cream"), (*u.shape, 3)), "tan", .35 + .3 * noise(u, v, 5, 3, 112))
    paint = mix(paint, color("couch"), step(.035, .05, border) * step(.085, .07, border))
    rows, columns = numbers.shape
    ink = numbers[np.clip((v * rows).astype(int), 0, rows - 1), np.clip((u * columns).astype(int), 0, columns - 1)]
    paint = mix(paint, color("barkDark"), ink)
    paint = dab(paint, "dirtDark", .45 * step(.3, .8, noise(u, v, 7, 4, 113) + .6 * (1 - v)))
    return paint, 1.0 * ink


def lamp(main, light, dark):
    def paint_(u, v):
        ribs = .5 + .5 * np.cos(v * 2 * np.pi * 7)
        paint = dab(np.broadcast_to(color(main), (*u.shape, 3)), light, .35 * ribs + .5 * np.exp(-(((u - .3) / .2) ** 2 + ((v - .68) / .16) ** 2)))
        edge = np.minimum.reduce([u, 1 - u, v, 1 - v])
        return dab(paint, dark, .8 * step(.09, .03, edge) + .25 * (1 - ribs)), ribs
    return paint_


def tread(u, v):
    block = (np.abs(((u * 46 + np.where(v > .5, 1, -1) * v * 3) % 1) - .5) < .34) & (np.abs(v - .5) > .05) & (np.abs(np.abs(v - .5) - .27) > .03)
    paint = dab(np.broadcast_to(color("vanBlack"), (*u.shape, 3)), "metalDark", .30 * block)
    return dab(paint, "dirtDark", .35 + .35 * noise(u, v, 20, 5, 115)), 1.2 * block


def trim(u, v):
    grain = noise(u, v, 26, 12, 117)
    paint = dab(np.broadcast_to(color("vanBlack"), (*u.shape, 3)), "metalDark", .26 + .18 * grain + .35 * step(.75, 1, v))
    return dab(paint, "dirtDark", .30 * step(.45, .0, v)), .2 * grain


def under(u, v):
    grain = noise(u, v, 9, 5, 119)
    return dab(np.broadcast_to(color("vanBlack"), (*u.shape, 3)), "barkDark", .30 + .30 * grain) * .7, .3 * grain


def mirror(u, v):
    slope = u * .8 + v
    paint = mix(color("grassLight"), color("horizon"), step(.34, .44, v + .05 * noise(u, v, 6, 3, 121)))
    paint = dab(paint, "foam", .55 * np.exp(-((slope - 1.05) / .10) ** 4) + .35 * np.exp(-((slope - .72) / .04) ** 4))
    edge = np.minimum.reduce([u, 1 - u, v, 1 - v])
    return dab(paint, "metalDark", .9 * step(.06, .03, edge)), np.zeros_like(u)


def plain_coat(u, v):
    return coat(u * 1.5, 1.2 + v * .5, 5)


def main():
    size = sheets.VAN_SIZE
    PALETTE.update({"trees" + str(k): one for k, one in enumerate(PALETTE["trees"])})
    paint, height = np.tile(color("vanCopper"), (size, size, 1)), np.zeros((size, size))
    walker, numbers = alpha("walker.png")[:, ::-1, 3], alpha("plate.png")[..., 0]
    small = {"wheel": wheel, "headlight": headlight, "chrome": chrome, "pipe": pipe, "plate": lambda u, v: plate(u, v, numbers), "amber": lamp("enamel", "petal", "red"),
             "tail": lamp("cap", "enamel", "red"), "tread": tread, "trim": trim, "under": under, "mirror": mirror, "coat": plain_coat}
    for name, (x, y, wide, tall) in sheets.VAN.items():
        block = np.s_[y:y + tall, x:x + wide]
        if name in small:
            paint[block], height[block] = small[name](*grid(wide, tall))
            continue
        # The same meters as shape.place_uv().
        a, b = np.meshgrid((np.arange(wide) + .5) / shape.SCALE + shape.STARTS[name][0], (np.arange(tall) + .5) / shape.SCALE + shape.STARTS[name][1])
        paint[block], height[block] = {"side": side, "front": front, "back": back, "top": top}[name](a, b, walker)
    save("Autumn_Van", paint)
    save("Autumn_Van_Normal", normals(height, 1.0), False)


if __name__ == "__main__":
    main()
