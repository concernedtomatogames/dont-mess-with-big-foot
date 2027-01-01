"""Makes the Disco Champion: one mesh on the skeleton of every human character, with its textures.

Run headless from the repository root, and then the levels of detail:
  blender -b --factory-startup -P ArtSource/DiscoChampion/build.py -- [--out FOLDER] [--size PIXELS] [--force] [--draft]
  blender -b --factory-startup Assets/Meshes/Characters/Photographer/DiscoChampion.blend -P ArtSource/Adventurer/levels.py

It never replaces a .blend that exists unless --force says so, because it is meant to be edited by hand.
--draft is faster, for a first look: rough shadows and no textures for the game.
To give him new weights after an edit, use `-- --weights FILE.blend`. rig.py alone would make his trousers follow his feet.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Adventurer")]
sys.dont_write_bytecode = True

import champion  # noqa: E402
import paint  # noqa: E402
import person  # noqa: E402
from body_template import smooth  # noqa: E402

TROUSERS, MEDAL = 1, 2
LOOSE = {"Pants": TROUSERS, "Medal": MEDAL}
# The first level of detail without these parts. The hair below the curls keeps their shape.
GONE_FROM = {"Curl": 2, "Zip": 3, "Ribbon": 3, "Medal": 3}


def reweigh(table, loose, p, names):
    """The bells of his trousers hang from his shins, and his medal stays flat."""
    for side, bone in ((1, "LeftLeg"), (-1, "RightLeg")):
        amount = (loose == TROUSERS) * (p[:, 0] * side > 0) * smooth(.330, .270, p[:, 2])
        table *= (1 - amount)[:, None]
        table[:, names.index(bone)] += amount
    table[loose == MEDAL] = table[loose == MEDAL].mean(axis=0)


if __name__ == "__main__":
    person.build(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [], "DiscoChampion", champion.champion, paint, LOOSE, GONE_FROM, reweigh)
