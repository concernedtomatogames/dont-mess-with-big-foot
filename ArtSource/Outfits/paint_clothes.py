"""Paints Autumn_Clothes, the texture of the clothes that everyone has from the start: a knitted beanie, a bucket hat with the flowers
of the seventies and a very long scarf. With a normal map. sheets.py in ArtSource/Cabin says where each patch is.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Outfits/paint_clothes.py
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Things"), os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
from paint_textures import color, grid, mix, noise, normals, save, step  # noqa: E402

# The stripes of the scarf, and how wide each one is.
STRIPES = (("comb", 3), ("cap", 2), ("cream", 1), ("couch", 3), ("honey", 2), ("bark", 1), ("cream", 2), ("cap", 3), ("couch", 1), ("comb", 2), ("bark", 2), ("honey", 2))


def dab(paint, name, share):
    return mix(paint, color(name), np.clip(share, 0, 1))


def flat(u, name):
    return np.broadcast_to(color(name), (*u.shape, 3))


def stitches(u, v, columns, rows):
    """Rows of little V, like in a knitted cloth: 1 on the yarn and 0 between."""
    x, y = u * columns, v * rows
    a = np.abs(x % 1 - .5)
    y = y + a * 1.1
    b = np.abs(y % 1 - .5)
    return step(.0, .22, .5 - a) * step(.02, .30, .5 - b) * (.75 + .25 * step(0, .2, a))


def knit(main, light, dark, ribs, columns, rows, seed):
    """Thick wool in ribs that go up."""
    def paint_(u, v):
        yarn = stitches(u, v, columns, rows)
        rib = .5 + .5 * np.cos(u * 2 * np.pi * ribs)
        patch, fuzz = noise(u, v, 6, 5, seed), noise(u, v, 90, 70, seed + 1)
        paint = dab(flat(u, main), light, .45 * rib * yarn + .14 * patch + .10 * fuzz)
        paint = dab(paint, dark, .62 * (1 - rib) ** 2 + .30 * (1 - yarn) - .12 * patch)
        return paint, 1.5 * rib + .9 * yarn + .2 * fuzz
    return paint_


def tuft(u, v):
    """The short ends of the wool in a pompom."""
    lines = noise(u + .03 * noise(u, v, 9, 9, 31), v, 46, 9, 32)
    patch = noise(u, v, 7, 7, 33)
    paint = dab(flat(u, "cream"), "foam", .5 * lines + .25 * patch)
    return dab(paint, "tan", -.75 * lines - .15 * patch), 1.3 * lines


def stripes(u, v):
    """u goes along the scarf, and the edges are at 0 and 1 of v."""
    total = sum(wide for _, wide in STRIPES)
    place = (u + .0035 * noise(u, v, 60, 14, 41)) % 1 * total
    paint, start = np.zeros((*u.shape, 3)), 0
    for name, wide in STRIPES:
        paint[(place >= start) & (place < start + wide)] = color(name)
        start += wide
    yarn = stitches(v, u, 15, 84)
    fuzz = noise(u, v, 200, 60, 42)
    paint = dab(paint, "foam", .16 * yarn + .08 * fuzz)
    paint = dab(paint, "barkDark", .34 * (1 - yarn) + .25 * step(.06, .0, np.minimum(v, 1 - v)))
    return paint, 1.1 * yarn + .2 * fuzz


def flowers(u, v):
    """Thick cotton with big simple flowers, each one a little different. It repeats from left to right."""
    weave, patch = noise(u, v, 160, 160, 51), noise(u, v, 6, 6, 52)
    paint = dab(flat(u, "denim"), "foam", .05 + .07 * weave + .05 * patch)
    paint = dab(paint, "barkDark", .10 * np.clip(-patch, 0, 1) + .05 * np.clip(-weave, 0, 1))
    luck = np.random.default_rng(7)
    raised = np.zeros_like(u)
    for k, (x, y, size) in enumerate(((.12, .20, .105), (.40, .32, .080), (.64, .14, .095), (.90, .36, .085), (.22, .60, .085), (.52, .66, .110), (.80, .72, .090), (.06, .88, .080), (.36, .92, .075),
                                      (.68, .96, .07))):
        a = (u - x + .5) % 1 - .5
        b = v - y
        turn, far = np.arctan2(b, a) + luck.random() * 6, np.hypot(a, b)
        edge = size * (.72 + .28 * np.abs(np.cos(turn * 2.5)) ** .7)
        petal = step(.004, -.004, far - edge)
        paint = mix(paint, color(("foam", "petal", "enamel")[k % 3]), petal)
        paint = dab(paint, "tan", .35 * petal * step(.35, .0, np.abs(np.cos(turn * 2.5))))
        middle = step(.004, -.004, far - size * .30)
        paint = mix(paint, color(("honey", "cap", "foam")[k % 3]), middle)
        raised = np.maximum(raised, .5 * petal + .3 * middle)
    return paint, .35 * weave + raised


def hem(u, v):
    """The plain cloth of the same hat, with rows of stitches, for its brim and its inside."""
    weave = noise(u, v, 160, 40, 61)
    paint = dab(flat(u, "denim"), "foam", .05 + .07 * weave)
    line = np.zeros_like(u)
    for y in (.16, .38, .60, .82):
        line = np.maximum(line, np.exp(-((v - y) / .022) ** 2) * step(-.2, .2, np.cos(u * 2 * np.pi * 40 + y * 9)))
    return dab(paint, "cream", .85 * line), .35 * weave + .8 * line


PAINTERS = {
    "wool": knit("comb", "foam", "leather", 20, 60, 30, 11), "woolFold": knit("cap", "enamel", "bark", 20, 60, 14, 21), "tuft": tuft, "stripes": stripes,
    "flowers": flowers, "hem": hem,
}


def main():
    size = sheets.CLOTHES_SIZE
    paint, height = np.tile(color("bark"), (size, size, 1)), np.zeros((size, size))
    for name, (x, y, wide, tall) in sheets.CLOTHES.items():
        u, v = grid(wide, tall)
        block = np.s_[y:y + tall, x:x + wide]
        paint[block], height[block] = PAINTERS[name](u, v)
    save("Autumn_Clothes", paint)
    save("Autumn_Clothes_Normal", normals(height, 1.1), False)


main()
