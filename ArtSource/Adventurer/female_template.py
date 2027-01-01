"""Makes BodyTemplateFemale.blend, the body that every woman of the game shares, from BodyTemplate.blend.

It is the same mesh with its points in other places: a narrower waist, shoulders and neck, slightly wider hips, a small chest,
thinner arms, a softer jaw and a smaller nose. Skeleton, weights, expressions, texture places and textures don't change, so the
same animations, outfits and hats work. The differences are small on purpose.

Run headless from the repository root. --force replaces a file that exists, and loses what was changed in it by hand:
  blender -b --factory-startup -P ArtSource/Adventurer/female_template.py -- [--force]
"""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

from body_template import CHIN, ELBOW, SHOULDER, WRIST, smooth  # noqa: E402

FOLDER = os.path.abspath(os.path.join(HERE, "../../Assets/Meshes/Characters/Photographer"))
MALE, FEMALE = (os.path.join(FOLDER, name + ".blend") for name in ("BodyTemplate", "BodyTemplateFemale"))

# How wide and how deep she is at each height, compared with the other body.
HEIGHTS = (.36, .50, .60, .655, .72, .80, .88, .97, 1.05, 1.11, 1.14)
WIDE = (1.0, 1.02, 1.05, 1.055, .98, .895, .90, .92, .92, .93, .96)
DEEP = (1.0, 1.01, 1.03, 1.035, .97, .92, .92, .94, .95, .96, .98)


def figure(p):
    """The new place of points of the body, in meters."""
    p = np.array(p, dtype=float)
    side = np.where(p[:, 0] < 0, -1.0, 1.0)
    x, y, z = np.abs(p[:, 0]), p[:, 1].copy(), p[:, 2].copy()

    # The arms, thinner around their bones. The hands stay, or gloves and cameras wouldn't fit.
    q = np.column_stack([x, y, z])
    for a, b, start, end in ((SHOULDER, ELBOW, .10, 1.0), (ELBOW, WRIST, 0.0, .96)):
        along = (b - a) / np.linalg.norm(b - a)
        t = (q - a) @ along
        long = np.linalg.norm(b - a)
        bone = a + np.clip(t, 0, long)[:, None] * along
        near = (np.linalg.norm(q - bone, axis=1) < .075) & (t > start * long) & (t <= end * long) & (x > .17)
        thin = .11 * smooth(.17, .22, x) * (1 - .5 * smooth(.335, .365, x))
        q = np.where(near[:, None], q + (bone - q) * thin[:, None], q)
    x, y, z = q.T

    # The trunk and the legs. Further out than the shoulders nothing moves, so the arms keep their place.
    trunk = smooth(.235, .165, x)
    new_x = x + x * (np.interp(z, HEIGHTS, WIDE) - 1) * trunk
    new_y = y + y * (np.interp(z, HEIGHTS, DEEP) - 1) * trunk

    # A small chest: one soft swelling on each side, a little fuller below.
    low = np.where(z < .978, .034, .050)
    swell = np.exp(-((new_x - .060) / .040) ** 2 - ((z - .978) / low) ** 2) * smooth(-.02, -.06, y)
    new_y -= .019 * swell

    # The neck, around its own middle.
    neck = .13 * smooth(1.120, 1.175, z) * smooth(1.320, 1.255, z) * (x < .10)
    new_x -= new_x * neck
    new_y -= (new_y - .016) * neck
    return np.column_stack([new_x * side, new_y, z])


def face(p):
    """The new place of points of the head. The eyes and the mouth stay, because textures and expressions count on them."""
    p = np.array(p, dtype=float)
    side = np.where(p[:, 0] < 0, -1.0, 1.0)
    x, h = np.abs(p[:, 0]), p[:, 2] - CHIN
    jaw = smooth(.175, .030, h) * smooth(.045, .125, x)
    out = p.copy()
    out[:, 0] = side * x * (1 - .115 * jaw)
    out[:, 2] += .016 * smooth(.075, .0, h) * smooth(.045, .135, x)
    return out


def nose(p):
    root = np.array([0, -.150, CHIN + .195])
    return root + (np.asarray(p) - root) * (.80, .78, .80)


def ears(p):
    middle = np.column_stack([np.where(p[:, 0] < 0, -.158, .158), np.full(len(p), .012), np.full(len(p), CHIN + .165)])
    return middle + (p - middle) * .90


def islands(mesh):
    """The number of the loose part of each point."""
    parent = list(range(len(mesh.vertices)))

    def first(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for edge in mesh.edges:
        parent[first(edge.vertices[0])] = first(edge.vertices[1])
    return np.array([first(i) for i in range(len(parent))])


def read(data):
    out = np.empty(len(data) * 3)
    data.foreach_get("co", out)
    return out.reshape(-1, 3)


def main(args):
    if os.path.exists(FEMALE) and "--force" not in args:
        sys.exit("BodyTemplateFemale.blend exists. Edit it, or add --force to make it again.")
    bpy.ops.wm.open_mainfile(filepath=MALE)
    bpy.context.preferences.filepaths.save_version = 0
    obj = next(o for o in bpy.data.objects if o.type == "MESH")
    mesh = obj.data
    names = {g.index: g.name for g in obj.vertex_groups if g.name.startswith("Part_")}
    tags = np.array([next(names[g.group] for g in v.groups if g.group in names) for v in mesh.vertices])
    blocks = mesh.shape_keys.key_blocks
    basis = read(blocks[0].data)
    one = islands(mesh)
    ways = np.full(len(tags), "", dtype="U8")
    ways[np.isin(tags, ("Part_Body", "Part_Arm_L", "Part_Arm_R", "Part_Leg_L", "Part_Leg_R"))] = "figure"
    for number in np.unique(one[tags == "Part_Head"]):
        mine = one == number
        low, high = basis[mine].min(axis=0), basis[mine].max(axis=0)
        if high[2] - low[2] > .3:
            ways[mine] = "face"
        elif max(abs(low[0]), abs(high[0])) < .05 and high[2] - low[2] > .08:
            ways[mine] = "nose"
        elif low[0] > .14 or high[0] < -.14:
            ways[mine] = "ears"
    print({str(way): int((ways == way).sum()) for way in np.unique(ways)})
    for block in blocks:
        p = read(block.data)
        for way, move in (("figure", figure), ("face", face), ("nose", nose), ("ears", ears)):
            p[ways == way] = move(p[ways == way])
        block.data.foreach_set("co", p.ravel())
    mesh.vertices.foreach_set("co", read(blocks[0].data).ravel())
    mesh.update()
    obj.name = mesh.name = "BodyTemplateFemale"
    obj["made"] = "ArtSource/Adventurer/female_template.py"
    bpy.ops.wm.save_as_mainfile(filepath=FEMALE, relative_remap=True)
    print("MADE", FEMALE)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
