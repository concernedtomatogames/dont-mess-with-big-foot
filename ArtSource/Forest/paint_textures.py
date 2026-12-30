"""Paints the textures of the forest: bark, wood, stump rings, grass and dirt, each with a normal map. All but the rings
repeat without a seam. The water has a mask for its foam instead of colors. Leaves are one flat color on purpose: leaf_shade
only makes it darker where little light gets in.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/Forest/paint_textures.py -- [NAME ...]
"""
import json
import math
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
FOLDER = os.path.join(HERE, "..", "..", "Assets", "Meshes", "Environment", "AutumnForest-new-meshes")
with open(os.path.join(HERE, "palette.json"), encoding="utf-8") as file:
    PALETTE = json.load(file)
RANDOM = np.random.default_rng(1967)


def color(name):
    return np.array([int(PALETTE[name][i:i + 2], 16) / 255 for i in (0, 2, 4)])


def grid(width, height):
    """u goes right and v goes up, both from 0 to 1."""
    return np.meshgrid((np.arange(width) + 0.5) / width, (np.arange(height) + 0.5) / height)


def step(start, end, x):
    t = np.clip((x - start) / (end - start), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, share):
    share = np.asarray(share)[..., None]
    return a * (1 - share) + b * share


def noise(u, v, columns, rows, seed=0):
    """Smooth noise between -1 and 1 that repeats every 1 in u and v."""
    table = np.random.default_rng(seed).random((rows, columns)) * 2 - 1
    x, y = u * columns, v * rows
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    f, g = x - i, y - j
    f, g = f * f * (3 - 2 * f), g * g * (3 - 2 * g)
    a, b = table[j % rows, i % columns], table[j % rows, (i + 1) % columns]
    c, d = table[(j + 1) % rows, i % columns], table[(j + 1) % rows, (i + 1) % columns]
    return (a * (1 - f) + b * f) * (1 - g) + (c * (1 - f) + d * f) * g


def cells(u, v, columns, rows, stretch=1.0, jitter=0.8, seed=0):
    """Distance to the border of each cell, and a random number for each. stretch makes them longer along v."""
    random = np.random.default_rng(seed)
    offset = (random.random((rows, columns, 2)) - 0.5) * jitter + 0.5
    # Every other column starts half a cell higher, so the ends of the plates never line up.
    offset[:, 1::2, 1] += 0.5
    value = random.random((rows, columns))
    x, y = u * columns, v * rows
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    first = np.full(u.shape, np.inf)
    second = np.full(u.shape, np.inf)
    owner = np.zeros(u.shape)
    for dy in range(-2, 3):
        for dx in range(-2, 3):
            a, b = (i + dx) % columns, (j + dy) % rows
            distance = np.hypot(i + dx + offset[b, a, 0] - x, (j + dy + offset[b, a, 1] - y) * stretch)
            nearer = distance < first
            second = np.where(nearer, first, np.minimum(second, distance))
            owner = np.where(nearer, value[b, a], owner)
            first = np.where(nearer, distance, first)
    return second - first, owner


def in_pixels(border):
    """The distance to the border of a cell in pixels, so that long cells don't get wide gaps at their ends."""
    slope = np.hypot(np.roll(border, -1, 0) - np.roll(border, 1, 0), np.roll(border, -1, 1) - np.roll(border, 1, 1)) / 2
    return border / np.maximum(slope, 1e-3)


def normals(height, strength):
    """From a height map. Unity and Blender both want green to point up."""
    x = (np.roll(height, 1, 1) - np.roll(height, -1, 1)) * strength
    y = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) * strength
    length = np.sqrt(x * x + y * y + 1)
    return np.stack([x / length, y / length, 1 / length], -1) * 0.5 + 0.5


def save(name, pixels, is_color=True):
    height, width = pixels.shape[:2]
    image = bpy.data.images.new(name, width, height, alpha=False, is_data=not is_color)
    flat = np.ones((height, width, 4), np.float32)
    flat[..., :3] = np.clip(pixels, 0, 1)
    image.pixels.foreach_set(flat.ravel())
    image.filepath_raw = os.path.abspath(os.path.join(FOLDER, "Textures", name + ".png"))
    image.file_format = "PNG"
    image.save()
    print("PAINTED", name, width, height)


# ---------------------------------------------------------------- textures

def bark():
    """Long soft grooves like carved clay, that part around one knot. The trunks use it once from the ground up."""
    u, v = grid(1024, 2048)
    # The knot, in units of its own size, and how much it pushes the grooves away.
    x, y = (u - 0.5) / 0.085, (v - 0.40) / 0.062
    knot = np.hypot(x, y)
    push = 0.055 * np.sign(x) * np.exp(-(knot / 1.6) ** 2) * np.minimum(np.abs(x) * 2, 1)
    bend = 0.045 * noise(u, v, 3, 3, 1) + 0.014 * noise(u, v, 7, 8, 2) - push
    wide = noise(u + bend, v, 11, 2, 5)
    thin = noise(u + bend, v, 34, 5, 6)
    grain = noise(u + bend, v, 110, 9, 7)
    # A groove runs where the noise crosses zero, but only along a part of the trunk.
    where = step(-0.1, 0.45, noise(u + bend, v, 7, 5, 8))
    groove = np.exp(-(wide / 0.085) ** 2) * where
    scratch = np.exp(-(thin / 0.10) ** 2) * step(0.0, 0.5, noise(u, v, 9, 7, 9))
    ring = np.exp(-((knot - 1.0) / 0.20) ** 2)
    hollow = 1 - step(0.45, 0.85, knot)
    calm = step(0.9, 1.5, knot)
    height = calm * (0.45 * wide + 0.12 * thin - 0.75 * groove - 0.18 * scratch) + 0.05 * grain + 0.55 * ring - 0.5 * hollow

    paint = mix(color("bark"), color("barkLight"), np.clip(0.30 * wide + 0.14 * thin + 0.08 * grain, 0, 1))
    paint = mix(paint, color("barkDark"), np.clip(-0.35 * wide - 0.14 * thin - 0.08 * grain, 0, 1))
    paint = mix(paint, color("barkDark"), np.clip(calm * (0.62 * groove + 0.25 * scratch) + 0.55 * hollow, 0, 1))
    paint = mix(paint, color("barkLight"), 0.40 * ring)
    # Lighter near the ground and darker under the crown.
    paint = mix(paint, color("barkLight"), 0.35 * (1 - step(0.0, 0.30, v)))
    paint = mix(paint, color("barkDark"), 0.50 * step(0.45, 1.0, v))
    save("Autumn_Bark", paint)
    save("Autumn_Bark_Normal", normals(height, 6.0), False)


def leaf_shade():
    """From where little light gets in, at the bottom, to full light at the top. It multiplies the one color of the leaves,
    so it has almost no color of its own: a warm shade would make the blue and green trees gray."""
    height = 256
    v = np.repeat(((np.arange(height) + 0.5) / height)[:, None], 16, 1)
    dark, middle, light = np.array([0.49, 0.48, 0.55]), np.array([0.83, 0.83, 0.87]), np.array([1.0, 1.0, 1.0])
    paint = np.where((v < 0.5)[..., None], mix(dark, middle, step(0, 0.5, v)), mix(middle, light, step(0.5, 0.95, v)))
    save("Autumn_LeafShade", paint)


def wood():
    """Weathered boards: long soft fibers with a few deep lines."""
    u, v = grid(1024, 2048)
    bend = 0.035 * noise(u, v, 3, 3, 11) + 0.012 * noise(u, v, 7, 6, 12)
    fiber = noise(u + bend, v, 26, 3, 13) * 0.55 + noise(u + bend, v, 80, 6, 14) * 0.3 + noise(u + bend, v, 190, 10, 15) * 0.15
    border, board = cells(u + bend, v, 8, 2, stretch=0.6, seed=16)
    line = step(0, 7, in_pixels(border))
    height = 0.6 * line + 0.35 * fiber

    paint = mix(color("woodDark"), color("wood"), step(-0.55, 0.25, fiber) * 0.75 + 0.25)
    paint = mix(paint, color("cream"), 0.16 * step(0.1, 0.7, fiber) + 0.06 * board)
    paint = mix(color("woodDark"), paint, 0.35 + 0.65 * line)
    save("Autumn_Wood", paint)
    save("Autumn_Wood_Normal", normals(height, 5.0), False)


def stump_rings():
    """The cut of the stump fills the circle that touches the sides."""
    u, v = grid(1024, 1024)
    x, y = (u - 0.5) / 0.485, (v - 0.5) / 0.485
    around, share = np.arctan2(y, x), np.hypot(x, y)
    turn = around / (2 * math.pi) + 0.5
    wobble = noise(turn, np.zeros_like(u) + 0.25, 7, 2, 21)
    # Wider rings on one side, like a tree that grew towards the light.
    ring = 6.0 * share ** 0.85 + (0.34 * wobble + 0.40 * np.cos(around - 0.7)) * share * (1.6 - share)
    line = (0.5 + 0.5 * np.cos(ring * 2 * math.pi)) ** 4
    ray = noise(turn, np.clip(share, 0, 1) * 0.4, 60, 3, 22) * np.minimum(share * 3, 1)
    paint = mix(color("cream"), color("dirtLight"), step(0.0, 1.0, share) * 0.8)
    paint = mix(paint, color("wood"), 0.75 * line)
    paint = paint * (1 + 0.05 * ray)[..., None]
    paint = mix(paint, color("bark"), step(0.95, 0.98, share))
    save("Autumn_StumpRings", paint)
    save("Autumn_StumpRings_Normal", normals(-0.5 * line + 0.05 * ray, 4.0), False)


def strokes(size, count, length, width, seed):
    """Short brush strokes that taper to a point. Returns their height and a random shade for each."""
    random = np.random.default_rng(seed)
    height, shade = np.zeros((size, size)), np.zeros((size, size))
    for _ in range(count):
        x, y, turn = random.random() * size, random.random() * size, random.random() * 2 * math.pi
        long, wide = length * random.uniform(0.6, 1.2), width * random.uniform(0.7, 1.2)
        curve = random.uniform(-0.25, 0.25)
        reach = int(long) + 2
        columns, rows = np.meshgrid(np.arange(-reach, reach + 1), np.arange(-reach, reach + 1))
        along = (columns * math.cos(turn) + rows * math.sin(turn)) / long
        across = (-columns * math.sin(turn) + rows * math.cos(turn)) - curve * long * along * along
        half = wide * np.clip(1 - np.abs(along) ** 1.6, 0, 1)
        cover = np.clip(half - np.abs(across) + 0.5, 0, 1) * (np.abs(along) < 1)
        a, b = (columns + int(x)) % size, (rows + int(y)) % size
        bump = np.clip(1 - np.abs(across) / np.maximum(half, 0.5), 0, 1) * (0.6 + 0.4 * along)
        height[b, a] = height[b, a] * (1 - cover) + (0.3 + bump) * cover
        shade[b, a] = shade[b, a] * (1 - cover) + random.uniform(-1, 1) * cover
    return height, shade


def grass():
    """Seen from above: soft patches with short blades, all close to one green."""
    size = 1024
    u, v = grid(size, size)
    height, shade = strokes(size, 9000, 26, 4.2, 31)
    patch = noise(u, v, 4, 4, 32) * 0.6 + noise(u, v, 9, 9, 33) * 0.4
    tone = 0.10 * shade + 0.20 * patch + 0.07 * (height - 0.6)
    paint = mix(color("grass"), color("grassLight"), np.clip(tone, 0, 1))
    paint = mix(paint, color("grassDark"), np.clip(-tone, 0, 1) * 1.6)
    save("Autumn_Grass", paint)
    save("Autumn_Grass_Normal", normals(height, 0.7), False)


def dirt():
    """Trodden earth, painted with wide soft strokes. The stones on it are models."""
    size = 1024
    u, v = grid(size, size)
    height, shade = strokes(size, 700, 120, 20, 41)
    soft = noise(u, v, 4, 4, 42) * 0.55 + noise(u, v, 11, 11, 43) * 0.3 + noise(u, v, 40, 40, 44) * 0.15
    tone = 0.75 * soft + 0.20 * shade
    paint = mix(color("dirt"), color("dirtLight"), np.clip(tone, 0, 1) * 0.8)
    paint = mix(paint, color("dirtDark"), np.clip(-tone, 0, 1) * 0.8)
    save("Autumn_Dirt", paint)
    save("Autumn_Dirt_Normal", normals(1.2 * soft + 0.10 * height, 2.4), False)


def water():
    """Red is a lace of foam, brightest where its threads cross, so a lower limit makes them thicker. Green is soft patches,
    for the places where there is foam, and blue is smaller ones. The normal map is ripples."""
    size = 1024
    u, v = grid(size, size)
    x = u + 0.030 * noise(u, v, 5, 5, 51) + 0.010 * noise(u, v, 13, 13, 52)
    y = v + 0.030 * noise(u, v, 5, 5, 53) + 0.010 * noise(u, v, 13, 13, 54)
    big, _ = cells(x, y, 7, 6, jitter=0.95, seed=55)
    small, _ = cells(x, y, 17, 16, jitter=0.95, seed=56)
    lace = np.maximum(1 - big / 0.75, 0.80 - small / 0.8)
    patch = noise(u, v, 4, 4, 57) * 0.65 + noise(u, v, 9, 9, 58) * 0.35
    detail = noise(u, v, 14, 14, 59) * 0.65 + noise(u, v, 31, 31, 60) * 0.35
    save("Autumn_Water_Mask", np.stack([lace, 0.5 + 0.6 * patch, 0.5 + 0.6 * detail], -1), False)

    ripple = noise(x, y, 6, 9, 61) + 0.45 * noise(x, y, 13, 17, 62) + 0.12 * noise(x, y, 29, 37, 63)
    save("Autumn_Water_Normal", normals(ripple, 9.0), False)


TEXTURES = {
    "bark": bark, "wood": wood, "stump_rings": stump_rings, "leaf_shade": leaf_shade, "grass": grass, "dirt": dirt, "water": water,
}

if __name__ == "__main__":
    names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for one in names or TEXTURES:
        TEXTURES[one]()
