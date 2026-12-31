"""Paints the two textures of Bigfoot's home, each with a normal map: Autumn_Cabin, the logs, planks and stones of the cabin,
and Autumn_Furniture, for his couch, TV and yogurt machine. The wood is the one of his boat, see paint_boat.py.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Cabin/paint_home.py -- [cabin] [furniture]
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
from boat import Strip  # noqa: E402
from paint_boat import lumps, wood  # noqa: E402
from paint_textures import color, grid, mix, noise, normals, save, step  # noqa: E402

LONG = sheets.METERS


def around_seam(distance):
    """The shortest way along a row, which has no ends."""
    return (distance + LONG / 2) % LONG - LONG / 2


# ---------------------------------------------------------------- logs

def log(row, s, v):
    """Hewn with an axe: flat sides with worn, broken ridges between them, deep cracks, big knots and a little bark left."""
    seed, random = row.seed * 13, np.random.default_rng(row.seed)
    high = row.height
    push, ring, hollow = np.zeros_like(s), np.zeros_like(s), np.zeros_like(s)
    for number in range(6):
        size = random.uniform(.026, .046)
        x = around_seam(s - (number + random.uniform(.2, .8)) * LONG / 6) / (size * 1.6)
        y = (v - high * random.uniform(.12, .88)) / size
        far = np.hypot(x, y) * (1 + .10 * lumps(s, v, 14, 14, seed + 20))
        push += size * 1.2 * np.sign(y) * np.exp(-(far / 2.0) ** 2) * np.minimum(np.abs(y) * 2, 1)
        ring = np.maximum(ring, np.exp(-((far - 1) / .26) ** 2))
        hollow = np.maximum(hollow, 1 - step(.35, .85, far))
    calm = 1 - np.maximum(ring, hollow)

    bend = v - push + .022 * lumps(s, v, .8, 2, seed + 1) + .006 * lumps(s, v, 3, 7, seed + 2)
    wide, thin = lumps(s, bend, .55, 11, seed + 3), lumps(s, bend, 1.4, 40, seed + 4)
    grain = lumps(s, bend, 4, 120, seed + 5)
    where = step(-.05, .45, lumps(s, bend, 1.1, 5, seed + 6))
    groove = np.exp(-(wide / .085) ** 2) * where
    scratch = np.exp(-(thin / .13) ** 2) * step(0, .5, lumps(s, v, 2.4, 9, seed + 7))

    # The flat sides. Each has its own tone, and the axe left a shallow bite every few centimeters.
    side = high / sheets.FACETS
    edge = v + .012 * lumps(s, v * 0 + .3, 2.2, 1, seed + 8) * np.sin(np.pi * np.clip(v / high, 0, 1)) + .005 * lumps(s, v, 11, 9, seed + 9)
    which = np.clip(np.floor(edge / side), 0, sheets.FACETS - 1).astype(int)
    from_ridge = np.abs(edge / side - np.round(edge / side)) * side
    tones = random.uniform(-1, 1, sheets.FACETS)[which]
    bites = lumps(s + .07 * which, which * .9 + .2 * v, 5.5, 1, seed + 10)
    bite_edge = np.exp(-(bites / .10) ** 2) * step(.0, .5, lumps(s, v, 1.2, 6, seed + 11)) * step(.012, .03, from_ridge)

    height = calm * (.42 * wide + .15 * thin - .95 * groove - .22 * scratch) + .07 * grain + .5 * ring - .6 * hollow + .20 * bites
    patch = lumps(s, v, .9, 3, seed + 12)
    paint = mix(color("bark"), color("barkLight"), np.clip(.50 + .16 * tones + .26 * patch + .12 * bites, 0, 1))
    paint = mix(paint, color("tan"), np.clip(.30 * wide + .18 * thin + .12 * grain, 0, 1) * .40)
    paint = mix(paint, color("barkDark"), np.clip(-.30 * wide - .18 * thin - .12 * grain, 0, 1))
    paint = mix(paint, color("barkDark"), np.clip(calm * (.72 * groove + .26 * scratch) + .66 * hollow, 0, 1))
    paint = mix(paint, color("tan"), .32 * ring + .16 * bite_edge)

    # Long cracks where the wood dried, black inside and light on one lip.
    for _ in range(5):
        start, reach, at = random.uniform(0, LONG), random.uniform(.5, 1.1), high * random.uniform(.1, .9)
        along = around_seam(s - start) / reach
        open_ = .0075 * np.clip(1 - along ** 2, 0, 1) ** .6
        off = v - push - at - .016 * lumps(s, v * 0 + .1, 1.6, 1, seed + 13) - .005 * lumps(s, v * 0 + .6, 9, 1, seed + 14)
        inside = (np.abs(along) < 1) * (1 - step(open_ * .5, open_ + .003, np.abs(off)))
        lip = (np.abs(along) < 1) * np.exp(-((off - open_ - .005) / .005) ** 2)
        paint = mix(mix(paint, color("tan"), .40 * lip), color("barkDark") * .42, inside)
        height = height + .4 * lip - 1.6 * inside

    # Ridges between the flat sides: rubbed light and chipped, with dirt next to them.
    chip = .004 + .011 * lumps(s, v, 3, 4, seed + 15) + .005 * lumps(s, v, 17, 15, seed + 16)
    worn = (1 - step(0, .010, from_ridge - chip)) * np.clip(.55 + .65 * lumps(s, v, 1.5, 4, seed + 17), 0, 1) * calm
    paint = mix(paint, color("barkDark"), .18 * np.exp(-((from_ridge - chip - .018) / .012) ** 2))
    paint = mix(paint, mix(color("tan"), color("cream"), np.full(s.shape, .12)), .58 * worn)
    height = height + .35 * worn

    # Bark that nobody took off: a dark crust with a clean edge that casts a thin shade.
    crust = lumps(s, v, .8, 2, seed + 18) + .22 * lumps(s, v, 5, 6, seed + 19) + .10 * lumps(s, v, 18, 18, seed + 21) - .70
    on = step(-.012, .012, crust)
    plates = np.exp(-(lumps(s, v + .012 * lumps(s, v, 6, 6, seed + 22), 3.2, 32, seed + 23) / .17) ** 2)
    bark = mix(mix(color("bark"), color("barkDark"), .42 + .20 * patch), color("barkDark") * .6, .75 * plates)
    bark = mix(bark, color("barkLight"), .55 * np.exp(-((crust - .022) / .016) ** 2))
    paint = mix(paint, color("barkDark"), .50 * (1 - on) * np.exp(-((crust + .015) / .03) ** 2))
    paint = mix(paint, bark, on)
    height = height * (1 - on) + on * (1.1 - .9 * plates)

    for number, at in enumerate(row.more.get("claws", ())):
        # Four claws, from the top outer side down. The wood below the surface is still fresh.
        for claw in range(4):
            lean = .10 + .03 * claw
            y = (v - high * .25) / (high * (.165 - .030 * abs(claw - 1.4)))
            x = around_seam(s - at) - (claw - 1.5) * .092 + lean * y * .55 + .006 * lumps(s, v, 5, 9, seed + 30 + claw + 7 * number)
            half = .0175 * np.clip(1 - y * y, 0, 1) ** .55 * (1 + .25 * lumps(s, v, 5, 30, seed + 40))
            cut = (np.abs(y) < 1) * (1 - step(half * .7, half + .003, np.abs(x)))
            core = (np.abs(y) < 1) * (1 - step(half * .05, half * .55 + .001, np.abs(x - half * .25)))
            lip = (np.abs(y) < 1.02) * np.exp(-((np.abs(x) - half - .006) / .005) ** 2)
            paint = mix(paint, color("barkDark"), .35 * lip)
            paint = mix(paint, mix(color("tan"), color("cream"), np.full(s.shape, .35)), .92 * cut)
            paint = mix(paint, color("barkDark"), .80 * core)
            height = height + .5 * lip - 1.5 * cut
    return paint, height


# ---------------------------------------------------------------- the other rows

def plank(row, s, v):
    nails = [(start + .16 + shift, 0, share) for start in sheets.STARTS for shift, share in ((0, .24), (.02, .77))]
    strip = Strip("plank", LONG, [(.0, row.height)], row.seed, bevel=.018, endless=True, nails=nails, tone=row.more["tone"])
    # wood() starts each strip at another place of its noise, and the nails and knots move with it.
    return wood(strip, s, v)


def edge(row, s, v):
    return wood(Strip("timber", LONG, [(0, .06)], row.seed, endless=True, tone=-.2), s, v)


def end(row, s, v):
    """The cut of a log: rings in the middle, and around them the light, flat bites of the axe."""
    wide = LONG / sheets.CUTS
    number = np.clip(np.floor(s / wide), 0, sheets.CUTS - 1).astype(int)
    random = np.random.default_rng(row.seed)
    paint, height = np.zeros((*s.shape, 3)), np.zeros_like(s)
    for one in range(sheets.CUTS):
        x, y = s - (one + .5) * wide, v - row.height / 2
        off = random.uniform(-.035, .035, 2)
        far, angle = np.hypot(x, y) / (row.height / 2), np.arctan2(y, x)
        rings = np.hypot(x - off[0], y - off[1]) + .007 * lumps(s, v, 9, 9, row.seed + 1) + .004 * lumps(s, v, 22, 22, row.seed + 2)
        line = (.5 + .5 * np.cos(rings * 2 * np.pi / .025)) ** 3
        cut = mix(color("tan"), color("wood"), np.clip(.30 + .60 * line + .2 * lumps(s, v, 6, 6, row.seed + 3), 0, 1))
        # Cracks from the middle to the outside.
        dry = np.zeros_like(s)
        for ray in random.uniform(-np.pi, np.pi, 4):
            turn = (angle - ray - .25 * lumps(s, v, 8, 8, row.seed + 4) + np.pi) % (2 * np.pi) - np.pi
            width = .010 * np.clip(1 - far / random.uniform(.55, .95), 0, 1) + .0008
            dry = np.maximum(dry, (np.abs(turn) < 1) * (1 - step(width * .4, width + .002, np.abs(np.sin(turn)) * far * row.height / 2))
                             * (far < .9))
        cut = mix(cut, color("barkDark") * .6, .85 * dry)
        # The bites, all around.
        bite = np.floor((angle / (2 * np.pi) + .5) * 9 + .35 * lumps(s, v, 5, 5, row.seed + 5))
        tone = np.modf(np.sin(bite * 12.9898 + one * 78.233) * 43758.5453)[0]
        chop = mix(color("tan"), color("barkLight"), np.clip(.42 + .30 * tone + .25 * lumps(s, v, 30, 6, row.seed + 6), 0, 1))
        outside = step(.56, .62, far + .03 * lumps(s, v, 12, 12, row.seed + 7))
        mine = mix(cut, chop, outside)
        mine = mix(mine, color("barkDark"), .30 * np.exp(-((far - .60) / .035) ** 2))
        mine = mix(mine, color("bark"), .75 * step(.90, .99, far + .03 * lumps(s, v, 14, 14, row.seed + 8)))
        here = number == one
        paint[here], height[here] = mine[here], (-.3 * line * (1 - outside) - 1.2 * dry + .5 * tone * outside)[here]
    return paint, height


def stone(row, s, v):
    """Soft patches and flat dabs, like the rocks of the forest from up close. The shape of each stone is in the model."""
    seed = row.seed * 13
    dabs = lumps(s + .03 * lumps(s, v, 5, 5, seed), v, 6, 8, seed + 1)
    soft = lumps(s, v, 1.6, 2, seed + 2)
    small = lumps(s, v, 24, 24, seed + 3)
    tone = .55 * step(-.05, .05, dabs) - .28 + .35 * soft + .14 * small
    paint = mix(color("rock"), color("cream"), np.clip(tone, 0, 1) * .42)
    paint = mix(paint, color("barkDark"), np.clip(-tone, 0, 1) * .42)
    crack = np.exp(-(lumps(s + .05 * small, v, 2.6, 3, seed + 4) / .022) ** 2) * step(.1, .5, lumps(s, v, 2, 3, seed + 5))
    paint = mix(paint, color("barkDark") * .7, .62 * crack)
    pits = step(.66, .80, lumps(s + .02 * lumps(s, v, 21, 21, seed + 9), v + .02 * lumps(s, v, 19, 19, seed + 10), 23, 23, seed + 6))
    paint = mix(paint, color("barkDark"), .20 * pits)
    lichen = step(.60, .66, lumps(s, v, 3, 3, seed + 7) + .25 * lumps(s, v, 14, 14, seed + 8))
    paint = mix(paint, color("grassLight"), .30 * lichen)
    return paint, .5 * step(-.05, .05, dabs) + .3 * soft + .15 * small - 1.2 * crack - .4 * pits


def clay(row, s, v):
    soft = .6 * lumps(s, v, 6, 9, row.seed) + .4 * lumps(s, v, 25, 25, row.seed + 1)
    paint = mix(color("dirt"), color("dirtLight"), np.clip(soft, 0, 1))
    return mix(paint, color("dirtDark"), np.clip(-soft, 0, 1)), .6 * soft


def cabin():
    size = sheets.SIZE
    paint, height = np.tile(color("bark"), (size, size, 1)), np.zeros((size, size))
    painters = {"log": log, "plank": plank, "edge": edge, "end": end, "stone": stone, "clay": clay}
    for row in sheets.ROWS:
        low = row.at - sheets.PAD
        high = min(row.at + int(row.height * sheets.SCALE + .999) + sheets.PAD, size)
        x, y = np.meshgrid(np.arange(size) + .5, np.arange(low, high) + .5)
        paint[low:high], height[low:high] = painters[row.kind](row, x / sheets.SCALE, (y - row.at) / sheets.SCALE)
    save("Autumn_Cabin", paint)
    save("Autumn_Cabin_Normal", normals(height, 1.25), False)


# ---------------------------------------------------------------- furniture

def spots(u, v, columns, rows, seed):
    return noise(u, v, columns, rows, seed)


def fabric(u, v):
    """Old corduroy: wide soft ribs, rubbed light in the middle, with a piped seam along its lower and upper limits."""
    bend = u + .006 * spots(u, v, 5, 6, 1)
    rib = .5 + .5 * np.cos(bend * 2 * np.pi * 34)
    weave = spots(u, v, 120, 160, 2)
    patch = .6 * spots(u, v, 3, 3, 3) + .4 * spots(u, v, 8, 8, 4)
    paint = mix(color("couch"), color("couchLight"), np.clip(.16 + .34 * rib + .34 * patch + .10 * weave, 0, 1))
    paint = mix(paint, color("couchDark"), np.clip(.55 * (1 - rib) ** 3 - .25 * patch, 0, 1))
    rubbed = step(.18, .55, .7 * spots(u, v, 4, 4, 5) + .3 * spots(u, v, 13, 13, 6)) * step(.15, .4, v) * step(.15, .4, 1 - v)
    paint = mix(paint, color("cream"), .20 * rubbed * (.4 + .6 * rib))
    seam = np.exp(-((np.abs(v - .5) - .47) / .010) ** 2)
    stitch = step(.2, .5, np.cos(u * 2 * np.pi * 46)) * np.exp(-((np.abs(v - .5) - .435) / .005) ** 2)
    paint = mix(paint, color("couchDark"), .7 * np.exp(-((np.abs(v - .5) - .452) / .008) ** 2))
    paint = mix(mix(paint, color("couchLight"), .75 * seam), color("cream"), .8 * stitch)
    return paint, .8 * rib + .12 * weave + 1.2 * seam


def patch(u, v):
    """A piece of an old checked shirt, sewn on with big stitches."""
    thread = spots(u, v, 90, 90, 11)
    a, b = step(-.1, .1, np.cos(u * 2 * np.pi * 3)), step(-.1, .1, np.cos(v * 2 * np.pi * 3))
    paint = mix(color("enamel"), color("cap"), .45 * a + .45 * b)
    line = np.exp(-(np.cos(u * 2 * np.pi * 3 + 1.2) / .10) ** 2) + np.exp(-(np.cos(v * 2 * np.pi * 3 + 1.2) / .10) ** 2)
    paint = mix(paint, color("cream"), np.clip(.50 * line, 0, 1))
    paint = paint * (1 + .10 * thread)[..., None]
    border = np.minimum.reduce([u, 1 - u, v, 1 - v]) + .008 * spots(u, v, 9, 9, 12)
    along = np.where(np.minimum(u, 1 - u) < np.minimum(v, 1 - v), v, u)
    sewn = np.exp(-((border - .075) / .016) ** 2) * step(-.1, .2, np.cos(along * 2 * np.pi * 9))
    paint = mix(paint, color("barkDark"), .45 * (1 - step(.0, .04, border)))
    return mix(paint, color("cream"), .95 * sewn), .3 * thread + 1.2 * sewn


def enamel(u, v):
    """Paint of the seventies, chipped down to the metal along both of its long edges."""
    soft = .6 * spots(u, v, 4, 3, 21) + .4 * spots(u, v, 14, 8, 22)
    paint = mix(color("enamel"), color("tan"), np.clip(.30 * soft, 0, 1))
    paint = mix(paint, color("red"), np.clip(-.45 * soft, 0, 1))
    border = np.minimum(v, 1 - v) + .05 * spots(u, v, 22, 8, 23) + .03 * spots(u, v, 70, 30, 24)
    few = step(-.1, .25, spots(u, v, 9, 3, 25))
    chip = (1 - step(.028, .040, border)) * few
    drop = step(.80, .83, spots(u, v, 30, 15, 26) + .2 * spots(u, v, 90, 45, 27))
    gone = np.maximum(chip, drop)
    paint = mix(paint, color("cream"), .5 * few * np.exp(-((border - .046) / .010) ** 2))
    paint = mix(paint, mix(color("metal"), color("barkDark"), .45 + .3 * spots(u, v, 40, 20, 28)), .9 * gone)
    return paint, .10 * soft - .9 * gone


def metal(u, v):
    """Dull tin, brushed from left to right, with dents, stains and a row of rivets near both long edges."""
    brushed = .6 * spots(u, v, 5, 90, 31) + .4 * spots(u, v, 14, 128, 32)
    soft = .6 * spots(u, v, 4, 3, 33) + .4 * spots(u, v, 11, 7, 34)
    paint = mix(color("metal"), color("foam"), np.clip(.22 * brushed + .30 * soft, 0, 1))
    paint = mix(paint, color("metalDark"), np.clip(-.30 * brushed - .50 * soft, 0, 1))
    rust = step(.45, .60, .7 * spots(u, v, 6, 4, 35) + .3 * spots(u, v, 30, 16, 36) + .35 * (np.abs(v - .5) - .25))
    paint = mix(paint, mix(color("bark"), color("copper"), .5 + .5 * spots(u, v, 24, 14, 37)), .62 * rust)
    x = (u * 14 % 1 - .5) / 14 * 2
    far = np.hypot(x, np.abs(v - .5) - .42) / .020
    rivet = 1 - step(.8, 1.05, far)
    paint = mix(paint, color("metalDark"), .6 * np.exp(-((far - 1.15) / .3) ** 2))
    paint = mix(paint, color("foam"), .45 * rivet * step(-.6, .8, (v - .5) * 0 + .5 - far * .4))
    return paint, .12 * brushed + .5 * soft + 1.5 * rivet - .3 * rust


def copper(u, v):
    """Warm copper with the marks of a hammer, and green where it never gets dry."""
    x, y = u + .016 * spots(u, v, 15, 9, 46), v + .03 * spots(u, v, 13, 8, 47)
    beat = np.abs(spots(x, y, 26, 13, 41))
    soft = .6 * spots(u, v, 4, 3, 42) + .4 * spots(u, v, 10, 6, 43)
    paint = mix(color("copper"), color("tan"), np.clip(.55 * beat + .30 * soft - .1, 0, 1))
    paint = mix(paint, color("barkDark"), np.clip(.30 - .8 * beat - .4 * soft, 0, 1) * .8)
    green = step(.10, .35, .6 * spots(u, v, 9, 5, 44) + .3 * spots(u, v, 32, 16, 45) + 1.3 * (np.abs(v - .5) - .34))
    return mix(paint, color("couchLight"), .45 * green), 1.1 * beat - .2 * green


def screen(u, v):
    """Off, so it only shows the light of the door on its round glass."""
    x, y = 2 * u - 1, 2 * v - 1
    far = (np.abs(x) ** 3.2 + np.abs(y) ** 3.2) ** (1 / 3.2)
    paint = mix(color("screen"), color("screenDark"), np.clip(.25 + .75 * far - .35 * (y - x) / 2, 0, 1))
    slope = x * .45 + y
    shine = (np.exp(-((slope - .55) / .13) ** 4) + .6 * np.exp(-((slope - .22) / .05) ** 4)) * (1 - step(.62, .82, far)) * step(-.75, -.3, x)
    paint = mix(paint, color("foam"), .42 * np.clip(shine, 0, 1))
    line = .5 + .5 * np.cos(v * 2 * np.pi * 42)
    paint = paint * (1 - .07 * line)[..., None]
    return mix(paint, color("screenDark") * .6, step(.93, 1.0, far)), np.zeros_like(u)


def dial(u, v):
    """The gauge of the yogurt machine: it always points to the end of the scale."""
    x, y = 2 * u - 1, 2 * v - 1
    far, angle = np.hypot(x, y), np.arctan2(y, x)
    paint = mix(color("cream"), color("tan"), np.clip(.25 + .5 * spots(u, v, 5, 5, 51) + .5 * step(.5, .9, far), 0, 1))
    turn = (np.pi * 1.2 - angle) % (2 * np.pi) / (1.4 * np.pi)
    scale = (turn < 1) & (far > .62) & (far < .80)
    paint = np.where((scale & (turn > .72))[..., None], color("cap"), paint)
    mark = (np.abs((turn * 8 + .5) % 1 - .5) < .07) & (turn < 1.02) & (far > .56) & (far < .82)
    paint = np.where(mark[..., None], color("barkDark"), paint)
    way = np.pi * 1.2 - 1.4 * np.pi * .90
    along, across = x * np.cos(way) + y * np.sin(way), -x * np.sin(way) + y * np.cos(way)
    hand = (along > -.18) & (along < .66) & (np.abs(across) < .055 * (1 - along / .75))
    paint = np.where((hand | (far < .11))[..., None], color("barkDark"), paint)
    rim = step(.86, .90, far)
    return mix(paint, mix(color("copper"), color("tan"), .5 + .5 * spots(u, v, 9, 9, 52)), rim), .9 * rim


def grille(u, v):
    """The slots of the speaker, and plain dark plastic below."""
    slot = step(.2, .6, np.cos(v * 2 * np.pi * 9)) * step(.08, .13, u) * step(.08, .13, 1 - u) * step(.28, .30, v)
    paint = mix(color("bark"), color("barkDark"), .45 + .35 * spots(u, v, 6, 6, 61))
    return mix(paint, color("barkDark") * .35, slot), -1.5 * slot


def bezel(u, v):
    """Cream plastic gone yellow, for the frame of the screen and the buttons."""
    soft = .6 * spots(u, v, 5, 4, 71) + .4 * spots(u, v, 18, 10, 72)
    paint = mix(color("cream"), color("tan"), np.clip(.28 + .40 * soft, 0, 1))
    scuff = np.exp(-(spots(u, v, 14, 30, 73) / .03) ** 2) * step(.2, .5, spots(u, v, 7, 5, 74))
    return mix(paint, color("bark"), .35 * scuff), .1 * soft - .4 * scuff


def furniture():
    size = sheets.FURNITURE_SIZE
    paint, height = np.tile(color("bark"), (size, size, 1)), np.zeros((size, size))
    painters = {"fabric": fabric, "patch": patch, "enamel": enamel, "metal": metal, "copper": copper, "screen": screen, "dial": dial,
                "grille": grille, "bezel": bezel}
    for name, (x, y, wide, tall) in sheets.PATCHES.items():
        u, v = grid(wide, tall)
        block = np.s_[y:y + tall, x:x + wide]
        paint[block], height[block] = painters[name](u, v)
    save("Autumn_Furniture", paint)
    save("Autumn_Furniture_Normal", normals(height, 1.1), False)


def main():
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for paint in (cabin, furniture):
        if not names or paint.__name__ in names:
            paint()


if __name__ == "__main__":
    main()
