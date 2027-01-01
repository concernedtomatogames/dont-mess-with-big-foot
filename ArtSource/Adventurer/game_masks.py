"""Makes the extra textures that the game needs of a character, from the ones that build.py paints.

<Name>_Smoothness.png: smoothness in the alpha channel, as Unity's materials want it.
Adventurer_Sweater.png: white where the sweater is, because it takes the color of each player. The others get a
<Name>_Dyed.png for that from their own build.py.

Run from the repository root, with Python, Pillow and NumPy: python ArtSource/Adventurer/game_masks.py [NAME]
"""
import sys

import numpy as np
from PIL import Image, ImageFilter

NAME = sys.argv[1] if len(sys.argv) > 1 else "Adventurer"
FOLDER = "Assets/Meshes/Characters/Photographer/%s_" % NAME
SIZE = (1024, 1024)

rough = np.asarray(Image.open(FOLDER + "Roughness.png").convert("L").resize(SIZE, Image.LANCZOS))
packed = np.zeros((*SIZE, 4), np.uint8)
packed[..., 3] = 255 - rough
Image.fromarray(packed, "RGBA").save(FOLDER + "Smoothness.png")
if NAME != "Adventurer":
    sys.exit()

color = np.asarray(Image.open(FOLDER + "BaseColor.png").convert("RGB").resize(SIZE, Image.LANCZOS), float) / 255
high, low = color.max(axis=2), color.min(axis=2)
r, g, b = color[..., 0], color[..., 1], color[..., 2]
hue = np.where(high == r, (g - b) / np.maximum(high - low, 1e-4), 99) * 60
wool = ((high - low) / np.maximum(high, 1e-4) > 0.66) & (hue < 24) & (r > 0.25)
mask = Image.fromarray((wool * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(7)).filter(ImageFilter.MaxFilter(3))
mask.filter(ImageFilter.GaussianBlur(0.8)).save(FOLDER + "Sweater.png")
