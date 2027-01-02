"""Paints the small star that shines over a banana on the ground. Needs numpy and Pillow:

    python ArtSource/Things/paint_glint.py

White, because the particles give it its color.
"""
import os

import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Textures", "Glint.png")
SIZE, BIG = 128, 4

ys, xs = np.mgrid[0:SIZE * BIG, 0:SIZE * BIG]
x, y = (np.abs((v + .5) / (SIZE * BIG) * 2 - 1) for v in (xs, ys))
# Four thin points, and a soft light in the middle.
star = np.clip((.97 - (x ** .5 + y ** .5)) / .1, 0, 1)
light = np.clip(1 - np.hypot(x, y) / .45, 0, 1) ** 2 * .55
alpha = (np.maximum(star, light) * 255).astype(np.uint8)
picture = np.dstack([np.full_like(alpha, 255)] * 3 + [alpha])
Image.fromarray(picture, "RGBA").resize((SIZE, SIZE), Image.LANCZOS).save(OUT)
