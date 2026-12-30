"""Paints the yogurt that flies, lies on the ground and covers the lens. Needs numpy and Pillow:

    python ArtSource/Yogurt/paint_yogurt.py

Every picture is a pile of round blobs that melt together, lit from the top left like a thick cream. The colors come from
"yogurt" in ArtSource/Forest/palette.json.
"""
import json
import os

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "Textures", "Yogurt")
PALETTE = os.path.join(HERE, "..", "Forest", "palette.json")
SMOOTH = 2  # Painted at twice the size, then shrunk.


def find(tree, name):
    """The color with this name, wherever it is in the palette."""
    if isinstance(tree, dict):
        if isinstance(tree.get(name), str):
            return tree[name]
        for value in tree.values():
            found = find(value, name)
            if found:
                return found
    return None


def rgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (0, 2, 4)], float) / 255


with open(PALETTE, encoding="utf8") as file:
    BASE = rgb(find(json.load(file), "yogurt"))
LIGHT = BASE + (1 - BASE) * 0.62
DARK = BASE * np.array([0.86, 0.66, 0.76])


def paint(name, width, height, blobs, thick=1.0):
    """blobs: rows of x, y, radius, in shares of the height."""
    w, h = width * SMOOTH, height * SMOOTH
    ys, xs = np.mgrid[0:h, 0:w]
    xs, ys = xs / h, ys / h
    field = np.zeros((h, w))
    for x, y, r in blobs:
        reach = r * 2.2
        x0, x1 = int(max(0, (x - reach) * h)), int(min(w, (x + reach) * h) + 1)
        y0, y1 = int(max(0, (y - reach) * h)), int(min(h, (y + reach) * h) + 1)
        if x1 <= x0 or y1 <= y0:
            continue
        d2 = (xs[y0:y1, x0:x1] - x) ** 2 + (ys[y0:y1, x0:x1] - y) ** 2
        field[y0:y1, x0:x1] += np.clip(1 - d2 / reach ** 2, 0, 1) ** 3
    edge = (1 - 1 / 2.2 ** 2) ** 3
    inside = field - edge
    # Steep at the rim and nearly flat on top.
    tall = np.sqrt(np.clip(inside, 0, None) / (inside.max() + 1e-9)) ** 0.8
    up = tall * 0.05 * thick * h
    gy, gx = np.gradient(up)
    for _ in range(2):
        gx = (gx + np.roll(gx, 2, 0) + np.roll(gx, 2, 1) + np.roll(gx, -2, 0) + np.roll(gx, -2, 1)) / 5
        gy = (gy + np.roll(gy, 2, 0) + np.roll(gy, 2, 1) + np.roll(gy, -2, 0) + np.roll(gy, -2, 1)) / 5
    normal = np.dstack([-gx, -gy, np.ones_like(gx)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    sun = np.array([-0.5, -0.65, 0.6])
    sun /= np.linalg.norm(sun)
    light = np.clip(normal @ sun, 0, 1)
    flat = sun[2]
    shade = np.clip((light - flat) / (1 - flat), 0, 1)[..., None]
    dark = np.clip((flat - light) / flat, 0, 1)[..., None]
    color = BASE * (1 - shade) + LIGHT * shade
    color = color * (1 - dark) + DARK * dark
    half = sun + np.array([0, 0, 1])
    half /= np.linalg.norm(half)
    shine = np.clip(normal @ half, 0, 1)[..., None] ** 60
    color = color + (1 - color) * np.where(shine > 0.45, 0.75, shine * 0.5)
    slope = np.hypot(*np.gradient(field)) + 1e-9
    alpha = np.clip(inside / slope / (1.2 * SMOOTH) + 0.5, 0, 1) * (field > 0)
    # The color goes on past the rim, or a dark line would show around it.
    color = np.where(alpha[..., None] > 0, color, BASE)
    image = Image.fromarray((np.dstack([color, alpha]) * 255 + 0.5).clip(0, 255).astype(np.uint8), "RGBA")
    image = image.resize((width, height), Image.LANCZOS)
    os.makedirs(OUT, exist_ok=True)
    image.save(os.path.join(OUT, name + ".png"), optimize=True)
    print(name, width, height, "covers %.0f%%" % (100 * np.asarray(image)[..., 3].mean() / 255))


def splat(random, x, y, size, arms, reach):
    """A puddle with arms that end in drops, like something thrown hard."""
    blobs = [(x, y, size)]
    for i in range(9):
        a = random.uniform(0, 2 * np.pi)
        blobs.append((x + np.cos(a) * size * 0.65, y + np.sin(a) * size * 0.65, size * random.uniform(0.4, 0.62)))
    start = random.uniform(0, 2 * np.pi)
    for i in range(arms):
        a = start + (i + random.uniform(-0.3, 0.3)) / arms * 2 * np.pi
        far = size * random.uniform(0.75, 1) * reach
        thin = size * random.uniform(0.13, 0.22)
        for share in np.linspace(0.3, 1, 12):
            blobs.append((x + np.cos(a) * far * share, y + np.sin(a) * far * share, thin * (1.15 - 0.55 * share)))
        blobs.append((x + np.cos(a) * far, y + np.sin(a) * far, thin * 1.25))
        if random.random() < 0.6:
            more = far * random.uniform(1.18, 1.3)
            blobs.append((x + np.cos(a) * more, y + np.sin(a) * more, thin * random.uniform(0.5, 0.8)))
    return blobs


def drips(random, blobs, x, y, width, count, length):
    """Yogurt that runs down from a puddle."""
    for i in range(count):
        at = x + width * (random.uniform(-0.9, 0.9))
        far = length * random.uniform(0.4, 1)
        thin = random.uniform(0.016, 0.028)
        for share in np.linspace(0, 1, 22):
            blobs.append((at, y + far * share, thin * (1 - 0.35 * share)))
        blobs.append((at, y + far, thin * 1.5))


def main():
    random = np.random.default_rng(7)
    paint("Yogurt_Drop", 128, 128, [(0.5, 0.52, 0.27), (0.46, 0.44, 0.2), (0.58, 0.56, 0.19)], 1.6)
    for i in range(3):
        paint("Yogurt_Splat%d" % i, 512, 512, splat(random, 0.5, 0.5, 0.2, 9 + i, 1.95), 1.2)
    for i in range(3):
        blobs = splat(random, 0.5, 0.36, 0.17 + 0.02 * i, 8 + i, 1.75)
        drips(random, blobs, 0.5, 0.42, 0.16, 4 + i, 0.42)
        paint("Yogurt_Lens%d" % i, 768, 768, blobs, 1.0)


if __name__ == "__main__":
    main()
