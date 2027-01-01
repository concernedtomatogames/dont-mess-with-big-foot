"""Makes the Painter: one mesh on the skeleton of every human character, with its textures.

Run headless from the repository root, and then the levels of detail:
  blender -b --factory-startup -P ArtSource/Painter/build.py -- [--out FOLDER] [--size PIXELS] [--force] [--draft]
  blender -b --factory-startup Assets/Meshes/Characters/Photographer/Painter.blend -P ArtSource/Adventurer/levels.py

It never replaces a .blend that exists unless --force says so, because it is meant to be edited by hand.
--draft is faster, for a first look: rough shadows and no textures for the game.
To give her new weights after an edit, use `-- --weights FILE.blend`.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Adventurer")]
sys.dont_write_bytecode = True

import paint  # noqa: E402
import painter  # noqa: E402
import person  # noqa: E402

BRUSH = 1
LOOSE = {one: BRUSH for one in ("Handle", "Metal", "Bristle", "Loop")}
# The first level of detail without these parts. What is below them keeps their shape.
GONE_FROM = {"Lock": 2, "Button": 2, "Handle": 2, "Metal": 2, "Bristle": 2, "Loop": 2}


def reweigh(table, loose, p, names):
    """The brush doesn't bend."""
    table[loose == BRUSH] = 0
    table[loose == BRUSH, names.index("RightUpLeg")] = 1


if __name__ == "__main__":
    person.build(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [], "Painter", painter.painter, paint, LOOSE, GONE_FROM, reweigh, female=True)
