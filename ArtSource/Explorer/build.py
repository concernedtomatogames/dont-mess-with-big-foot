"""Makes the Explorer: one mesh on the skeleton of every human character, with its textures.

Run headless from the repository root, and then the levels of detail:
  blender -b --factory-startup -P ArtSource/Explorer/build.py -- [--out FOLDER] [--size PIXELS] [--force] [--draft]
  blender -b --factory-startup Assets/Meshes/Characters/Photographer/Explorer.blend -P ArtSource/Adventurer/levels.py

It never replaces a .blend that exists unless --force says so, because it is meant to be edited by hand.
--draft is faster, for a first look: rough shadows and no textures for the game.
To give her new weights after an edit, use `-- --weights FILE.blend`. rig.py alone would leave her braid on her shoulder when she
turns her head.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Adventurer")]
sys.dont_write_bytecode = True

import explorer  # noqa: E402
import paint  # noqa: E402
import person  # noqa: E402
from body_template import smooth  # noqa: E402

BRAID, GEAR = 1, 2
LOOSE = {"Braid": BRAID, "Core": BRAID, "Tie": BRAID, "Tuft": BRAID, "Rope": GEAR, "Strap": GEAR, "Pouch": GEAR}
# The first level of detail without these parts. What is below them keeps their shape.
GONE_FROM = {"Braid": 2, "Cord": 2, "Buckle": 2, "Strap": 2, "Lock": 3}


def reweigh(table, loose, p, names):
    """The braid starts on her head and ends on her chest. The rope and the pouch keep their shape."""
    mine = loose == BRAID
    low, lower = smooth(1.330, 1.215, p[mine, 2]), smooth(1.215, 1.110, p[mine, 2])
    table[mine] = 0
    table[mine, names.index("Head")] = 1 - low
    table[mine, names.index("Neck")] = low * (1 - lower)
    table[mine, names.index("Spine2")] = low * lower
    table[loose == GEAR] = 0
    table[loose == GEAR, names.index("Hips")] = 1


if __name__ == "__main__":
    person.build(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [], "Explorer", explorer.explorer, paint, LOOSE, GONE_FROM,
                 reweigh, female=True)
