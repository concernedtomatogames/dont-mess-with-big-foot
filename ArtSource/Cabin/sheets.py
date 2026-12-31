"""Where everything is in the two textures of Bigfoot's home. paint_home.py paints them and kit.py puts them on the models.

The cabin has far too many logs for each one to have its own paint. So the texture is made of long rows, 7.3 m from left to
right, that repeat without a seam. Every log takes a row, starts at another place of it and may run backwards.
"""
SIZE = 2048
METERS = 7.3                # the noise of paint_boat.py repeats after this distance
SCALE = SIZE / METERS       # pixels in a meter
PAD = 8


class Row:
    def __init__(self, kind, height, seed, **more):
        self.kind, self.height, self.seed, self.more = kind, height, seed, more
        self.at = 0         # its first pixel, from below

    def uv(self, s, v):
        return s / METERS, (self.at + v * SCALE) / SIZE


# Three nails in every row of planks, where each plank can start.
STARTS = (0.0, METERS / 3, METERS * 2 / 3)
FACETS = 8                  # flat sides that the axe left on a log
CLAWS = (2.0, 3.0)          # where the scratches are on the last row of logs. The rest of it, from 3.6 to 8.8, has none

LOGS = [Row("log", 1.34, 3), Row("log", 1.34, 8), Row("log", 1.34, 14, claws=CLAWS)]
PLANKS = [Row("plank", 0.44, 21, tone=0.1), Row("plank", 0.44, 27, tone=-0.35), Row("plank", 0.44, 34, tone=0.45)]
EDGE = Row("edge", 0.08, 40)
END = Row("end", 0.46, 50)  # 14 round cuts next to each other
STONE = Row("stone", 0.62, 60)
CLAY = Row("clay", 0.10, 70)
CUTS = 14

ROWS = [*LOGS, *PLANKS, EDGE, END, STONE, CLAY]
_next = 0
for _row in ROWS:
    _row.at = _next + PAD
    _next += int(_row.height * SCALE + 0.999) + 2 * PAD
assert _next <= SIZE, _next

# The furniture: x, y, width and height in pixels, from the bottom left.
FURNITURE_SIZE = 1024
PATCHES = {
    "fabric": (0, 0, 512, 512), "patch": (512, 0, 256, 256), "dial": (768, 0, 256, 256), "screen": (512, 256, 256, 256),
    "grille": (768, 256, 256, 256), "enamel": (0, 512, 512, 256), "metal": (512, 512, 512, 256), "copper": (0, 768, 512, 256),
    "bezel": (512, 768, 512, 256),
}


def patch_uv(name, u, v):
    x, y, wide, tall = PATCHES[name]
    inside = 5
    return ((x + inside + u * (wide - 2 * inside)) / FURNITURE_SIZE, (y + inside + v * (tall - 2 * inside)) / FURNITURE_SIZE)
