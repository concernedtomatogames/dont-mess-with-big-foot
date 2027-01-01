"""Paints Autumn_Wheelchair, the texture of the wheelchair, with a normal map. It is the same age as the van: copper paint with
chips and dust, brown leather, and the stripes of its sunset. sheets.py in ArtSource/Cabin says where each patch is.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Wheelchair/paint_wheelchair.py
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", one) for one in ("Cabin", "Forest", "Things", "Van")]
import sheets  # noqa: E402
from paint_textures import color, grid, mix, noise, normals, save, step  # noqa: E402
from paint_things import dab, soft, strokes  # noqa: E402
from paint_van import chrome, coat  # noqa: E402

STRIPES = ("petal", "enamel", "cap")


def base(name, u):
    return np.broadcast_to(color(name), (*u.shape, 3))


def line(distance, width):
    return np.exp(-(distance / width) ** 2)


def worn(paint, height, u, v, seed, dust=.35):
    """Chips down to the metal, and the dust of the forest."""
    chip = step(.80, .85, noise(u, v, 23, 15, seed) + .28 * noise(u, v, 44, 36, seed + 1))
    rim = line(noise(u, v, 23, 15, seed) + .28 * noise(u, v, 44, 36, seed + 1) - .79, .03)
    paint = dab(paint, "tan", .35 * rim)
    paint = dab(paint, "metalDark", .85 * chip)
    return dab(paint, "dirtDark", dust * step(.1, .8, soft(u, v, seed + 2))), height - .6 * chip


def frame(u, v):
    """The tubes. u goes along them and v around them."""
    paint, height = coat(u * 1.5, 1.2 + .5 * np.sin(v * 2 * np.pi), 205)
    paint = dab(paint, "petal", .30 * line(v - .25, .07))      # the sky, on the upper side
    paint = dab(paint, "barkDark", .30 * line(v - .75, .16))
    return worn(paint, height, u, v, 211)


def stripes(paint, height, distance, wide):
    """Three bands next to each other, each one a little further."""
    for k, name in enumerate(STRIPES):
        inside = step(0, .006, distance - k * wide) * step(0, .006, (k + .86) * wide - distance)
        paint = dab(paint, name, .92 * inside)
        height = height + .35 * inside
    return paint, height


def leather(u, v, seed):
    patch, grain = soft(u, v, seed), noise(u + .02 * noise(u, v, 17, 17, seed + 1), v, 46, 46, seed + 2)
    paint = dab(base("leather", u), "tan", .30 * patch + .15 * grain)
    paint = dab(paint, "barkDark", -.42 * patch - .15 * grain)
    fold = line(noise(u, v, 5, 7, seed + 3), .05) * step(0, .4, noise(u, v, 4, 4, seed + 4))
    return dab(paint, "barkDark", .32 * fold), .25 * grain - .6 * fold


def seam(paint, height, distance, along, count):
    """Two edges pressed together, with light thread over them."""
    paint = dab(paint, "barkDark", .75 * line(distance, .006) + .25 * line(distance, .022))
    thread = line(np.abs(distance) - .017, .0042) * step(-.1, .25, np.cos(along * 2 * np.pi * count))
    return dab(paint, "cream", .85 * thread), height - 1.4 * line(distance, .009) + .6 * thread


def foot(u, v, x, y, size):
    """Bigfoot's sole: 1 inside. Like the one on the photos."""
    a, b = (u - x) / size, (v - y) / size
    sole = np.hypot(a / (.21 + .055 * np.clip(b + .1, -.4, .5)), (b + .08) / .34)
    parts = [sole]
    for k, (p, q, r) in enumerate(((-.165, .335, .082), (-.045, .385, .062), (.060, .375, .055), (.150, .335, .050), (.222, .270, .045))):
        parts.append(np.hypot((a - p) / r, (b - q) / (r * 1.15)))
    return step(1.06, .94, np.minimum.reduce(parts) + .03 * noise(u, v, 40, 40, 231))


def backrest(u, v):
    """Its back, which the others see most: leather with the van's sunset, and a footprint of Bigfoot. u goes right and v up."""
    paint, height = leather(u, v, 221)
    # The stripes come down from one side and go around the footprint.
    far = np.hypot(u - .5, v - .56)
    paint, height = stripes(paint, height, np.where(v > .56, far - .235, np.abs(u - .5) - .235), .046)
    mark = foot(u, v, .5, .50, .50)
    paint = dab(paint, "cream", .90 * mark * (.88 + .12 * noise(u, v, 30, 30, 233)))
    edge = np.minimum.reduce([u, 1 - u, v, 1 - v])
    along = np.where(np.minimum(u, 1 - u) < np.minimum(v, 1 - v), v, u)
    paint, height = seam(paint, height + .5 * mark, edge - .045, along, 30)
    return dab(paint, "dirtDark", .45 * step(.28, .0, v + .10 * noise(u, v, 7, 5, 235))), height


def cushion(u, v):
    """Quilted in long rolls, rubbed light where one sits."""
    paint, height = leather(u, v, 241)
    rolls = 6
    x = u * rolls
    b = np.abs(x % 1 - .5)
    paint = dab(paint, "tan", .30 * np.cos(np.pi * b) ** 2 + .12 * line(np.hypot(u - .5, v - .5), .3))
    height = height + 1.6 * np.cos(np.pi * b)
    return seam(paint, height, (.5 - b) / rolls, v, 26)


def steel(u, v):
    return chrome(u, v)


def rubber(u, v, seed, dusty):
    grain = noise(u, v, 40, 20, seed)
    paint = dab(base("vanBlack", u), "metalDark", .20 + .12 * grain)
    return dab(paint, "dirtDark", dusty * (.55 + .45 * noise(u, v, 9, 5, seed + 1))), .2 * grain


def knobs(u, v):
    """The tops of the blocks that hold on to the mud: light where they wear."""
    paint, height = rubber(u, v, 251, .55)
    return dab(paint, "dirt", .40 * step(.1, .6, noise(u, v, 24, 7, 253))), height


def tire(u, v):
    """A white band on the side that one sees. v goes from the rim outside, over the ground, to the rim inside."""
    paint, height = rubber(u, v, 255, .35)
    band = step(.16, .18, v) * step(.31, .29, v)
    return dab(paint, "cream", .80 * band * (.9 + .1 * noise(u, v, 30, 4, 257))), height + .3 * band


def grip(u, v):
    return rubber(u, v, 259, .15)


def hub(u, v):
    """The cap of the wheel, like the sunset of the van, with a bolt in the middle."""
    x, y = 2 * u - 1, 2 * v - 1
    far = np.hypot(x, y)
    grain = noise(u, v, 14, 14, 261)
    paint = dab(base("vanCopper", u), "enamel", .25 + .2 * grain)
    height = np.zeros_like(u)
    for name, outer in (("cap", .80), ("enamel", .62), ("petal", .44)):
        paint = dab(paint, name, .95 * step(outer + .01, outer - .01, far))
    paint = dab(paint, "barkDark", .5 * line(far - .90, .03))
    steel_, _ = chrome(u, v)
    bolt = step(.215, .195, far)
    paint = mix(paint, steel_, bolt)
    paint = dab(paint, "barkDark", .7 * line(far - .215, .025))
    return dab(paint, "dirtDark", .28 * step(.1, .7, noise(u, v, 6, 6, 263))), height + .8 * bolt


def guard(u, v):
    """The plate between the clothes and the wheel: copper with the stripes going up to the back."""
    paint, height = coat(u, 1.2 + v * .6, 265)
    paint, height = stripes(paint, height, v - .22 - .30 * (1 - u) ** 2, .15)
    return worn(paint, height, u, v, 267, .25)


def tread_plate(u, v):
    """Where the feet are: metal with small raised diamonds."""
    grain = noise(u, v, 12, 12, 271)
    paint = dab(base("metal", u), "metalDark", .25 + .25 * grain)
    a, b = (u + v) * 7, (u - v) * 7
    flip = (np.floor(a) + np.floor(b)) % 2
    p, q = a % 1 - .5, b % 1 - .5
    bump = step(1, .6, np.where(flip > 0, np.hypot(p / .40, q / .14), np.hypot(p / .14, q / .40)))
    paint = dab(paint, "foam", .55 * bump)
    return dab(paint, "dirtDark", .50 * (1 - bump) * step(-.3, .5, grain)), 1.2 * bump


PAINTERS = {"backrest": backrest, "cushion": cushion, "frame": frame, "hub": hub, "guard": guard, "steel": steel, "knobs": knobs, "tire": tire, "grip": grip,
            "step": tread_plate}


def main():
    size = sheets.WHEELCHAIR_SIZE
    paint, height = np.tile(color("vanCopper"), (size, size, 1)), np.zeros((size, size))
    for name, (x, y, wide, tall) in sheets.WHEELCHAIR.items():
        block = np.s_[y:y + tall, x:x + wide]
        paint[block], height[block] = PAINTERS[name](*grid(wide, tall))
    save("Autumn_Wheelchair", paint)
    save("Autumn_Wheelchair_Normal", normals(height, 1.0), False)


if __name__ == "__main__":
    main()
