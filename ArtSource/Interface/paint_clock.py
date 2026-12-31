"""Paints the clock of the match: its face and its two hands, in the colors and with the wobbly lines of the interface.

The hands point up and turn around the middle of their image. Run from the repository root with Python, Pillow and NumPy:
  python ArtSource/Interface/paint_clock.py
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Interface")
CREAM, BROWN, ORANGE = (255, 243, 220), (59, 42, 32), (217, 105, 30)
SIZE, BIG = 256, 4
rng = np.random.default_rng(1967)


def blob(pen, middle, radius, color, wobble=0.012):
    """A circle drawn by hand."""
    phases = rng.uniform(0, 2 * math.pi, 4)
    points = []
    for i in range(180):
        a = 2 * math.pi * i / 180
        r = radius * (1 + wobble * sum(math.sin(a * (k + 2) + p) / (k + 1.5) for k, p in enumerate(phases)))
        points.append((middle[0] + r * math.cos(a), middle[1] + r * math.sin(a)))
    pen.polygon(points, fill=color)


def stroke(pen, start, end, wide, thin, color):
    """A line with round ends that gets thinner."""
    for i in range(121):
        t = i / 120
        r = wide + (thin - wide) * t
        x, y = start[0] + (end[0] - start[0]) * t, start[1] + (end[1] - start[1]) * t
        pen.ellipse([x - r, y - r, x + r, y + r], fill=color)


def canvas():
    image = Image.new("RGBA", (SIZE * BIG, SIZE * BIG), (0, 0, 0, 0))
    return image, ImageDraw.Draw(image)


def save(image, name, back):
    """The empty corners get the color of the edge, so nothing dark shows around it."""
    small = np.array(image.resize((SIZE, SIZE), Image.LANCZOS))
    small[small[..., 3] == 0, :3] = back
    Image.fromarray(small, "RGBA").save(os.path.join(OUT, name + ".png"))


half = SIZE * BIG / 2
face, pen = canvas()
blob(pen, (half, half), 118 * BIG, BROWN)
blob(pen, (half, half), 102 * BIG, CREAM)
# A little shade at the top, as if the rim were higher than the paper.
shade = Image.new("L", face.size, 0)
ImageDraw.Draw(shade).ellipse([half - 102 * BIG, half - 102 * BIG, half + 102 * BIG, half + 102 * BIG], fill=70)
ImageDraw.Draw(shade).ellipse([half - 100 * BIG, half - 90 * BIG, half + 100 * BIG, half + 110 * BIG], fill=0)
face.paste(BROWN, (0, 0), shade.filter(ImageFilter.GaussianBlur(4 * BIG)))
for hour in range(12):
    a = math.radians(hour * 30 + rng.uniform(-1, 1))
    big = hour % 3 == 0
    inner, outer = (70, 87) if big else (80, 88)
    ends = [(half + math.sin(a) * r * BIG, half - math.cos(a) * r * BIG) for r in (inner, outer)]
    stroke(pen, *ends, (6.5 if big else 4) * BIG, (6.5 if big else 4) * BIG, BROWN)
save(face, "Clock", BROWN)

for name, length, wide, color in (("ClockHour", 50, 9.5, BROWN), ("ClockMinute", 76, 7, ORANGE)):
    hand, pen = canvas()
    stroke(pen, (half, half + 12 * BIG), (half, half - length * BIG), wide * BIG, wide * 0.6 * BIG, color)
    if name == "ClockMinute":
        blob(pen, (half, half), 13 * BIG, BROWN)
    save(hand, name, color)
