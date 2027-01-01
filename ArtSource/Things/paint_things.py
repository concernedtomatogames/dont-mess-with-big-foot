"""Paints Autumn_Things, the texture of everything small: what the photographers throw, what Bigfoot carries, the plants of
his garden and the clothes of a gardener. With a normal map. sheets.py in ArtSource/Cabin says where each patch is.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Things/paint_things.py
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
from paint_textures import cells, color, grid, mix, noise, normals, save, step  # noqa: E402


def spots(u, v, columns, rows, seed):
    return noise(u, v, columns, rows, seed)


def soft(u, v, seed, size=4):
    return .6 * spots(u, v, size, size, seed) + .4 * spots(u, v, size * 3, size * 3, seed + 1)


def strokes(u, v, columns, rows, seed, bend=.02):
    """Short strokes of a brush that go up."""
    return spots(u + bend * spots(u, v, 5, 5, seed + 9), v, columns, rows, seed)


def dab(paint, name, share):
    return mix(paint, color(name), np.clip(share, 0, 1))


def plain(u, v, main, light, dark, seed, much=.4):
    """A color that somebody painted by hand: patches, a few strokes, and darker below."""
    patch, line = soft(u, v, seed), strokes(u, v, 26, 5, seed + 3)
    paint = np.broadcast_to(color(main), (*u.shape, 3))
    paint = dab(paint, light, much * (.7 * patch + .5 * line) + .22 * step(.45, 1, v))
    paint = dab(paint, dark, much * (-.7 * patch - .5 * line) + .30 * step(.45, 0, v))
    return paint, .25 * patch + .18 * line


# ---------------------------------------------------------------- what they throw

def rubber(u, v):
    """Cheap rubber with the feathers pressed into it, in rows that overlap. u goes from the tail to the head."""
    paint, height = plain(u, v, "rubber", "foam", "straw", 1, .35)
    rows = 15
    x, y = v * 12, u * rows
    x = x + .5 * (np.floor(y) % 2)
    a, b = x % 1 - .5, y % 1
    # Each feather is a round tongue that points to the tail.
    edge = np.hypot(a * 1.5, np.clip(.62 - b, 0, 1)) - .52
    line = np.exp(-(edge / .07) ** 2) * step(.02, .12, u) * step(.80, .62, u)
    paint = dab(paint, "biscuit", .55 * line)
    paint = dab(paint, "foam", .35 * np.exp(-((edge + .18) / .09) ** 2) * step(.80, .62, u))
    # Dirty where the teeth of the dog have been.
    bite = step(.55, .70, spots(u, v, 11, 9, 7)) * step(.75, .55, u)
    return dab(paint, "barkLight", .28 * bite), height - .8 * line - .5 * bite


def rubber_red(u, v):
    paint, height = plain(u, v, "cap", "enamel", "red", 11, .5)
    return dab(paint, "foam", .30 * np.exp(-((v - .78) / .07) ** 2)), height


def rubber_orange(u, v):
    paint, height = plain(u, v, "honey", "petal", "enamel", 17, .5)
    ring = np.exp(-(np.cos(u * 2 * np.pi * 9) / .35) ** 2) * step(.1, .0, np.abs(v - .5) - .38)
    return dab(paint, "red", .22 * ring), height - .3 * ring


def banana_skin(u, v):
    """v goes from the stalk to the tip, and u across a flap."""
    patch, line = soft(u, v, 21), strokes(u, v, 30, 4, 24)
    paint = np.broadcast_to(color("banana"), (*u.shape, 3))
    paint = dab(paint, "petal", .5 * patch + .3 * line)
    paint = dab(paint, "foam", .28 * np.exp(-((u - .5) / .07) ** 2) * step(.0, .25, v))
    paint = dab(paint, "honey", .45 * step(.22, .0, np.minimum(u, 1 - u)) + .25 * np.clip(-patch, 0, 1))
    paint = dab(paint, "leafLight", .55 * step(.22, .02, v + .05 * patch))
    # Brown where it is old: freckles, bruises and the tip.
    freckle = step(.76, .84, spots(u, v, 15, 22, 27) + .2 * spots(u, v, 40, 40, 28))
    bruise = step(.84, .90, spots(u, v, 5, 6, 29) + .22 * spots(u, v, 18, 18, 30))
    tip = step(.90, .97, v + .03 * spots(u, v, 9, 9, 31))
    paint = dab(paint, "bark", np.maximum(.72 * freckle, .55 * bruise))
    return dab(paint, "barkDark", .88 * tip), .2 * line + .1 * patch - .3 * bruise


def banana_inside(u, v):
    line = strokes(v, u, 5, 22, 33)
    paint = np.broadcast_to(color("bananaInside"), (*u.shape, 3))
    paint = dab(paint, "banana", .42 * np.clip(line, 0, 1) + .55 * step(.14, .0, np.minimum(u, 1 - u)))
    return dab(paint, "tan", .5 * np.clip(-line, 0, 1)), .5 * line


def biscuit(u, v):
    """The top of the treat, seen from above: a baked bone with a paw and holes. things.py has its outline."""
    patch, crumbs = soft(u, v, 41), .6 * spots(u + .01 * spots(u, v, 30, 30, 45), v, 34, 34, 43) + .4 * spots(u, v, 17, 17, 46)
    paint = np.broadcast_to(color("biscuit"), (*u.shape, 3))
    paint = dab(paint, "tan", .40 + .40 * patch + .22 * crumbs)
    paint = dab(paint, "biscuitDark", .55 * np.clip(-patch, 0, 1) + .25 * np.clip(-crumbs, 0, 1))
    x, y = (u - .5), (v - .5)
    pad = np.minimum.reduce([np.hypot(x / .085, (y + .05) / .070)] + [np.hypot((x - a) / .034, (y - b) / .045) for a, b in
                                                                       ((-.105, .035), (-.038, .085), (.038, .085), (.105, .035))])
    pad = pad + .06 * spots(u, v, 20, 20, 44)
    press = 1 - step(.9, 1.06, pad)
    lip = np.exp(-((pad - 1.14) / .10) ** 2)
    paint = dab(dab(paint, "biscuitDark", .78 * press), "tan", .55 * lip)
    holes = np.zeros_like(u)
    for a, b in ((-.33, .09), (-.33, -.09), (.33, .09), (.33, -.09), (-.22, 0), (.22, 0)):
        holes = np.maximum(holes, 1 - step(.016, .024, np.hypot(x - a, y - b)))
    paint = dab(paint, "barkDark", .85 * holes)
    return paint, .3 * patch + .3 * crumbs - 1.6 * press + .5 * lip - 1.4 * holes


def flour(u, v):
    """The sides of the treat, darker below, where the tray was."""
    crumbs = spots(u, v, 30, 20, 47)
    paint = np.broadcast_to(color("biscuit"), (*u.shape, 3))
    return dab(dab(paint, "biscuitDark", .8 * step(.75, .1, v) + .3 * crumbs), "tan", .35 * step(.7, 1, v)), .4 * crumbs


def eye(u, v):
    x, y = 2 * u - 1, 2 * v - 1
    far = np.hypot(x, y)
    paint = dab(np.broadcast_to(color("foam"), (*u.shape, 3)), "tan", .5 * step(.6, 1, far))
    paint = dab(paint, "barkDark", 1 - step(.42, .50, np.hypot(x - .08, y)))
    paint = dab(paint, "foam", 1 - step(.10, .16, np.hypot(x - .24, y - .20)))
    return dab(paint, "barkDark", step(.86, .94, far)), np.zeros_like(u)


# ---------------------------------------------------------------- what people wear and carry

def ribbon(u, v):
    weave = spots(u, v, 128, 40, 51)
    fold = spots(u, v, 9, 2, 52)
    paint = np.broadcast_to(color("cap"), (*u.shape, 3))
    paint = dab(paint, "red", .4 - .5 * fold)
    paint = dab(paint, "enamel", .35 * np.clip(fold, 0, 1) + .12 * weave)
    edge = np.exp(-((np.abs(v - .5) - .40) / .035) ** 2)
    return dab(paint, "cream", .75 * edge), .2 * weave + .5 * fold


def leather(u, v):
    patch, grain = soft(u, v, 55), spots(u + .02 * spots(u, v, 17, 17, 56), v, 26, 26, 57)
    paint = dab(np.broadcast_to(color("leather"), (*u.shape, 3)), "tan", .40 * patch + .18 * grain)
    paint = dab(paint, "barkDark", -.45 * patch - .18 * grain)
    fold = np.exp(-(spots(u, v, 5, 8, 58) / .05) ** 2) * step(0, .4, spots(u, v, 4, 4, 59))
    paint = dab(paint, "barkDark", .45 * fold)
    edge = np.minimum.reduce([u, 1 - u, v, 1 - v])
    along = np.where(np.minimum(u, 1 - u) < np.minimum(v, 1 - v), v, u)
    sewn = np.exp(-((edge - .07) / .012) ** 2) * step(-.1, .2, np.cos(along * 2 * np.pi * 18))
    return dab(paint, "cream", .8 * sewn), .3 * grain - .7 * fold + .6 * sewn


def wicker(u, v):
    """Flat strips of willow that go over and under the ribs."""
    columns, rows = 28, 11
    x, y = u * columns, v * rows
    over = (np.floor(x) + np.floor(y)) % 2
    a, b = x % 1 - .5, y % 1 - .5
    round_ = np.cos(np.pi * a) * np.where(over > 0, 1, .35)
    tone = spots(np.floor(x) / columns + .01, np.floor(y) / rows + .01, columns, rows, 61)
    fiber = spots(u, v, 40, 128, 62)
    paint = np.broadcast_to(color("straw"), (*u.shape, 3))
    paint = dab(paint, "tan", .40 * round_ + .30 * tone + .20 * fiber)
    paint = dab(paint, "bark", .75 * (1 - round_) ** 2 * .6 - .25 * tone)
    gap = step(.36, .48, np.abs(b))
    return dab(paint, "barkDark", .80 * gap), 1.3 * round_ - 1.2 * gap + .2 * fiber


def straw(u, v):
    """Braids of straw sewn in rows, for a hat. v goes from its middle to its edge."""
    rows = 13
    y = v * rows
    b = y % 1 - .5
    lean = u * 2 * np.pi * 42 + np.where(b > 0, 1, -1) * b * 7 + np.floor(y) * 1.3
    knit = .5 + .5 * np.cos(lean)
    tone = spots(u, np.floor(y) / rows + .01, 9, rows, 65)
    paint = np.broadcast_to(color("straw"), (*u.shape, 3))
    paint = dab(paint, "comb", .55 * knit + .25 * tone)
    paint = dab(paint, "cream", .30 * knit * np.cos(np.pi * b) ** 2 + .15 * tone)
    gap = np.exp(-((np.abs(b) - .5) / .10) ** 2)
    paint = dab(paint, "leather", .70 * gap + .22 * (1 - knit))
    stain = step(.45, .65, soft(u, v, 67))
    return dab(paint, "bark", .25 * stain), .9 * knit - 1.0 * gap


def canvas(u, v):
    """Thick green cloth of a gardener, faded, with a stitched border and some soil on it."""
    weave = spots(u, v, 128, 128, 71)
    patch = soft(u, v, 72)
    paint = np.broadcast_to(color("leaf"), (*u.shape, 3))
    paint = dab(paint, "couch", .42 + .30 * patch)
    paint = dab(paint, "leafLight", .22 * np.clip(patch, 0, 1) + .10 * weave)
    paint = dab(paint, "couchDark", .35 * np.clip(-patch, 0, 1) - .10 * weave)
    fold = np.exp(-(spots(u, v, 7, 2, 74) / .07) ** 2) * step(0, .4, spots(u, v, 3, 3, 75))
    paint = dab(paint, "couchDark", .35 * fold)
    edge = np.minimum.reduce([u, 1 - u, v, 1 - v])
    along = np.where(np.minimum(u, 1 - u) < np.minimum(v, 1 - v), v, u)
    sewn = np.exp(-((edge - .055) / .009) ** 2) * step(-.1, .2, np.cos(along * 2 * np.pi * 26))
    dirt = step(.30, .60, soft(u, v, 76, 6) + .5 * step(.35, .0, v))
    paint = dab(paint, "dirtDark", .42 * dirt * step(.6, .1, v))
    return dab(paint, "cream", .85 * sewn), .25 * weave - .5 * fold + .6 * sewn


def felt(u, v):
    """The simple hat: thick felt, rubbed light at its edges."""
    fuzz, patch = strokes(u, v, 22, 30, 81, .04), soft(u, v, 82)
    paint = np.broadcast_to(color("leather"), (*u.shape, 3))
    paint = dab(paint, "barkLight", .35 + .35 * patch + .18 * fuzz)
    paint = dab(paint, "bark", .5 * np.clip(-patch, 0, 1))
    return dab(paint, "tan", .45 * step(.90, .99, v)), .3 * fuzz


# ---------------------------------------------------------------- the garden

def leaves(main, light, seed):
    """One flat color, like the trees: only darker near the stalk, lighter at the tip, and a soft fold in the middle."""
    def paint_(u, v):
        patch = soft(u, v, seed, 3)
        paint = dab(np.broadcast_to(color(main), (*u.shape, 3)), light, .30 * v + .14 * patch)
        paint = dab(paint, "grassDark", .60 * step(.45, .0, v) - .12 * patch)
        fold = np.exp(-((u - .5) / .045) ** 2) * step(1, .8, v)
        return dab(paint, light, .40 * fold), .15 * patch - .5 * fold
    return paint_


def fruit(main, light, dark, ribs, seed):
    def paint_(u, v):
        patch = soft(u, v, seed, 3)
        paint = dab(np.broadcast_to(color(main), (*u.shape, 3)), light, .35 * step(.45, .9, v) + .25 * patch)
        paint = dab(paint, dark, .45 * step(.5, .0, v) - .2 * patch)
        line = np.exp(-(np.sin(u * np.pi * ribs) / .22) ** 2) if ribs else np.zeros_like(u)
        shine = np.exp(-(((u - .3) / .06) ** 2 + ((v - .72) / .10) ** 2))
        return dab(dab(paint, dark, .55 * line), "foam", .55 * shine), .2 * patch - .8 * line
    return paint_


def carrot(u, v):
    paint, height = plain(u, v, "carrot", "petal", "enamel", 95, .5)
    ring = step(.55, .8, spots(u, v, 5, 24, 97))
    return dab(paint, "barkLight", .45 * ring), height - .5 * ring


def petal(u, v):
    line = strokes(u, v, 9, 2, 101)
    paint = dab(np.broadcast_to(color("petal"), (*u.shape, 3)), "honey", .75 * step(.55, .0, v) + .25 * line)
    return dab(paint, "foam", .22 * step(.7, 1, v)), .3 * line


def seeds(u, v):
    """The middle of a sunflower."""
    x, y = 2 * u - 1, 2 * v - 1
    far, angle = np.hypot(x, y), np.arctan2(y, x)
    grain = np.cos(angle * 21 + far * 26) * np.cos(angle * 13 - far * 30)
    paint = dab(np.broadcast_to(color("bark"), (*u.shape, 3)), "barkDark", .55 - .5 * grain + .4 * step(.45, .1, far))
    return dab(paint, "honey", .7 * step(.2, .8, grain) * step(.35, .8, far)), .8 * grain


def stalk(u, v):
    line = strokes(v, u, 4, 14, 105)
    paint = dab(np.broadcast_to(color("leaf"), (*u.shape, 3)), "leafLight", .25 + .4 * line)
    return dab(paint, "grassDark", -.4 * line + .3 * step(.4, 0, u)), .5 * line


def soil(u, v):
    """Freshly dug and damp: round clods with light tops, a few stones and bits of straw."""
    patch, clods, small = soft(u, v, 111), spots(u, v, 30, 15, 113), spots(u, v, 84, 42, 114)
    lump = .6 * clods + .4 * small
    paint = np.broadcast_to(color("soil"), (*u.shape, 3))
    paint = dab(paint, "dirtDark", .55 * np.clip(lump, 0, 1) + .25 * patch)
    paint = dab(paint, "soilDark", .85 * np.clip(-lump, 0, 1) - .15 * patch)
    edge, kind = cells(u, v, 30, 15, seed=115)
    stone = step(.25, .40, edge + .10 * small) * (kind > .93)
    paint = dab(paint, "stone", .8 * stone)
    chip = np.exp(-(spots(u, v, 22, 30, 116) / .05) ** 2) * step(.55, .7, spots(u, v, 20, 11, 117))
    return dab(paint, "straw", .8 * chip), 1.2 * lump + 1.0 * stone


def cardboard(u, v):
    """Its back: brown paper, with the waves below showing as soft lines, dents, tape and a wet corner."""
    patch, grain = soft(u, v, 121), spots(u, v, 128, 64, 123)
    wave = np.cos(u * 2 * np.pi * 54)
    paint = np.broadcast_to(color("cardboard"), (*u.shape, 3))
    paint = dab(paint, "tan", .35 * patch + .10 * wave + .15 * grain)
    paint = dab(paint, "cardboardDark", -.45 * patch - .10 * wave - .12 * grain)
    crease = np.exp(-(spots(u, v, 3, 4, 124) / .018) ** 2) * step(.1, .5, spots(u, v, 3, 3, 125))
    paint = dab(paint, "cardboardDark", .6 * crease)
    return paint, .10 * wave + .1 * grain - .7 * crease


PAINTERS = {
    "rubber": rubber, "rubberRed": rubber_red, "rubberOrange": rubber_orange, "bananaSkin": banana_skin, "bananaInside": banana_inside,
    "biscuit": biscuit, "flour": flour, "eye": eye, "ribbon": ribbon, "leather": leather, "wicker": wicker, "straw": straw, "canvas": canvas,
    "felt": felt, "leaf": leaves("leaf", "leafLight", 85), "leafLight": leaves("leafLight", "petal", 88),
    "tomato": fruit("tomato", "enamel", "cap", 0, 91), "pumpkin": fruit("pumpkin", "petal", "red", 8, 93), "carrot": carrot, "petal": petal,
    "seeds": seeds, "stalk": stalk, "soil": soil, "cardboard": cardboard,
}


def main():
    size = sheets.THINGS_SIZE
    paint, height = np.tile(color("bark"), (size, size, 1)), np.zeros((size, size))
    for name, (x, y, wide, tall) in sheets.SMALL.items():
        u, v = grid(wide, tall)
        block = np.s_[y:y + tall, x:x + wide]
        paint[block], height[block] = PAINTERS[name](u, v)
    save("Autumn_Things", paint)
    save("Autumn_Things_Normal", normals(height, 1.1), False)


if __name__ == "__main__":
    main()
