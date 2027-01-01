"""Paints Autumn_Glasses, the texture of every pair of glasses. It has no normal map: in the game they only shine. sheets.py in
ArtSource/Cabin says where each patch is.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Glasses/paint_glasses.py
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Cabin"), os.path.join(HERE, "..", "Forest")]
import sheets  # noqa: E402
from paint_textures import color, grid, mix, noise, save, step  # noqa: E402


def flat(u, name):
    return np.broadcast_to(color(name), (*u.shape, 3))


def lens(top, bottom, seed):
    """Dark above and lighter below, with the sky in it: two bands of light that cross it. Nobody can see through, so the game needs
    nothing special to draw it."""
    def paint_(u, v):
        paint = mix(flat(u, top), color(bottom), .95 * step(.15, .95, 1 - v))
        across = u * .80 + v * .60 + .010 * noise(u, v, 4, 4, seed)
        light = step(.70, .725, across) * step(.825, .80, across) + .75 * step(.855, .875, across) * step(.915, .895, across)
        paint = mix(paint, color("foam"), .42 * light * step(.05, .55, v))
        return mix(paint, color("horizon"), .16 * step(.60, 1.0, v))
    return paint_


def tortoise(u, v):
    """The glasses of the Birdwatcher. Its two colors are in palette.md."""
    spot = np.clip(.5 + .9 * noise(u, v, 13, 4, 5) + .4 * noise(u, v, 31, 9, 6), 0, 1)
    dark, light = (np.array([int(one[i:i + 2], 16) / 255 for i in (0, 2, 4)]) for one in ("3A190C", "9C4E1E"))
    return mix(np.broadcast_to(dark, (*u.shape, 3)), light, spot)


def gold(u, v):
    """A bright line along the wire, as if it was always in the sun."""
    shine = np.exp(-((v - .30) / .10) ** 2) + .5 * np.exp(-((v - .72) / .08) ** 2)
    paint = mix(flat(u, "gold"), color("bark"), .18 + .35 * step(.55, .95, v) + .10 * np.clip(noise(u, v, 12, 3, 9), 0, 1))
    return mix(paint, color("sun"), np.clip(.60 * shine, 0, 1))


def plastic(main, dark):
    """Thick and a little worn at the edges."""
    def paint_(u, v):
        paint = mix(flat(u, main), color(dark), .30 + .28 * noise(u, v, 3, 3, 12))
        return mix(paint, color("foam"), .05 * np.clip(noise(u, v, 24, 24, 13), 0, 1))
    return paint_


PAINTERS = {
    "lensGreen": lens("screenDark", "screen", 1), "lensRed": lens("barkDark", "cap", 2), "tortoise": tortoise, "goldWire": gold,
    "frameBlack": plastic("vanBlack", "barkDark"), "frameTeal": plastic("couch", "couchDark"), "frameRed": plastic("cap", "red"),
}


def main():
    size = sheets.GLASSES_SIZE
    paint = np.tile(color("vanBlack"), (size, size, 1))
    for name, (x, y, wide, tall) in sheets.GLASSES.items():
        paint[y:y + tall, x:x + wide] = PAINTERS[name](*grid(wide, tall))
    save("Autumn_Glasses", paint)


main()
