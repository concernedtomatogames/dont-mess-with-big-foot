"""Makes the Rocker: one mesh on the skeleton of every human character, with its textures.

Run headless from the repository root, and then the levels of detail:
  blender -b --factory-startup -P ArtSource/Rocker/build.py -- [--out FOLDER] [--size PIXELS] [--force] [--draft]
  blender -b --factory-startup Assets/Meshes/Characters/Photographer/Rocker.blend -P ArtSource/Adventurer/levels.py

It never replaces a .blend that exists unless --force says so, because it is meant to be edited by hand.
--draft is faster, for a first look: rough shadows and no textures for the game.
To give him new weights after an edit, use `-- --weights FILE.blend`.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Adventurer")]
sys.dont_write_bytecode = True

import paint  # noqa: E402
import person  # noqa: E402
import rocker  # noqa: E402

# The first level of detail without these parts. What is below them keeps their shape.
GONE_FROM = {"Lock": 2, "Quiff": 3, "Curl": 3}


def reweigh(table, loose, p, names):
    """Everything follows the nearest place of his body."""


if __name__ == "__main__":
    person.build(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [], "Rocker", rocker.rocker, paint, {}, GONE_FROM, reweigh)
