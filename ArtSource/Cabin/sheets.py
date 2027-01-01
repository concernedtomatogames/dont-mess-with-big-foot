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


# The same for everything else that is small, see ArtSource/Things. Every name belongs to only one texture.
THINGS_SIZE = 1024
SMALL = {
    "rubber": (0, 0, 256, 256), "rubberRed": (256, 0, 128, 128), "rubberOrange": (384, 0, 128, 128), "bananaInside": (256, 128, 256, 128),
    "biscuit": (512, 0, 256, 256), "flour": (768, 0, 128, 128), "eye": (896, 0, 128, 128), "ribbon": (768, 128, 256, 128),
    "bananaSkin": (0, 256, 256, 256), "leather": (256, 256, 256, 256), "wicker": (512, 256, 256, 256), "straw": (768, 256, 256, 256),
    "canvas": (0, 512, 256, 256), "leaf": (256, 512, 128, 256), "leafLight": (384, 512, 128, 256), "tomato": (512, 512, 128, 128),
    "pumpkin": (640, 512, 128, 128), "petal": (512, 640, 128, 128), "carrot": (640, 640, 128, 128), "seeds": (768, 512, 128, 128),
    "felt": (896, 512, 128, 256), "stalk": (768, 640, 128, 128), "soil": (0, 768, 512, 256), "cardboard": (512, 768, 512, 256),
}


# The van. Its first four patches are pictures of the whole thing from a side, 355 pixels for each meter: see ArtSource/Van.
VAN_SIZE = 2048
VAN = {
    "side": (0, 0, 2048, 712), "top": (0, 712, 2048, 388), "front": (0, 1100, 756, 712), "back": (756, 1100, 756, 712),
    "wheel": (1512, 1100, 400, 400), "headlight": (1512, 1500, 200, 200), "plate": (1712, 1500, 240, 120), "amber": (1712, 1620, 120, 80),
    "tail": (1832, 1620, 120, 80), "chrome": (0, 1812, 512, 236), "tread": (512, 1812, 512, 118), "trim": (512, 1930, 256, 118),
    "pipe": (1024, 1812, 512, 118), "coat": (768, 1930, 512, 118), "mirror": (1536, 1812, 200, 236), "under": (1280, 1930, 256, 118),
}
# What only the photographers' studio has, see ArtSource/Studio.
STUDIO_SIZE = 1024
STUDIO = {
    "cork": (0, 0, 512, 384), "map": (512, 0, 384, 384), "pages": (896, 0, 128, 384), "rug": (0, 384, 512, 256), "moon": (512, 384, 256, 384),
    "foot": (768, 384, 256, 384), "album": (0, 640, 256, 256), "albumRed": (256, 640, 256, 256), "shade": (0, 896, 256, 128), "film": (256, 896, 128, 128),
    "bulb": (384, 896, 128, 128), "curtain": (512, 768, 256, 256), "print": (768, 768, 256, 256),
}
# The wheelchair that any character can use, see ArtSource/Wheelchair.
WHEELCHAIR_SIZE = 1024
WHEELCHAIR = {
    "backrest": (0, 0, 512, 512), "cushion": (512, 0, 512, 512), "frame": (0, 512, 512, 256), "hub": (512, 512, 256, 256), "guard": (768, 512, 256, 256),
    "steel": (0, 768, 512, 128), "knobs": (0, 896, 512, 128), "tire": (512, 768, 256, 128), "grip": (512, 896, 256, 128), "step": (768, 768, 256, 256),
}
# The clothes that everyone has, see ArtSource/Outfits.
CLOTHES_SIZE = 1024
CLOTHES = {
    "wool": (0, 0, 512, 256), "woolFold": (0, 256, 512, 128), "tuft": (0, 384, 256, 256), "hem": (256, 384, 256, 256), "flowers": (512, 0, 512, 512),
    "stripes": (0, 640, 1024, 256),
}
# The glasses, see ArtSource/Glasses.
GLASSES_SIZE = 512
GLASSES = {
    "lensGreen": (0, 0, 256, 256), "lensRed": (256, 0, 256, 256), "tortoise": (0, 256, 256, 128), "goldWire": (256, 256, 256, 128),
    "frameBlack": (0, 384, 128, 128), "frameTeal": (128, 384, 128, 128), "frameRed": (256, 384, 128, 128),
}
# The material, the size of its texture, and its patches.
TABLES = (("Autumn_Furniture", FURNITURE_SIZE, PATCHES), ("Autumn_Things", THINGS_SIZE, SMALL), ("Autumn_Van", VAN_SIZE, VAN), ("Autumn_Studio", STUDIO_SIZE, STUDIO),
          ("Autumn_Wheelchair", WHEELCHAIR_SIZE, WHEELCHAIR), ("Autumn_Clothes", CLOTHES_SIZE, CLOTHES),
          ("Autumn_Glasses", GLASSES_SIZE, GLASSES))


def table(name):
    return next(one for one in TABLES if name in one[2])


def owner(name):
    """The material with this row or patch."""
    return "Autumn_Cabin" if isinstance(name, Row) else table(name)[0]


def patch_uv(name, u, v):
    _, size, patches = table(name)
    x, y, wide, tall = patches[name]
    inside = 5
    return ((x + inside + u * (wide - 2 * inside)) / size, (y + inside + v * (tall - 2 * inside)) / size)
