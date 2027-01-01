"""Gives a human character the skeleton they all share.

The skeleton and its weights live in BodyTemplate.blend. Every other character gets a copy of that skeleton, and each
point of their clothes moves like the nearest point of the template's body. So a clip or a pose made for one works on all
of them, and weights painted by hand on the template reach the characters the next time this runs.

Run headless from the repository root. It saves the .blend file in place, and only touches its skeleton and weights:
  blender -b --factory-startup -P ArtSource/Adventurer/rig.py -- template [--replace]
  blender -b --factory-startup -P ArtSource/Adventurer/rig.py -- FILE.blend [--female] [--replace]
A woman is made around BodyTemplateFemale.blend, which has the same skeleton, so her file needs --female.
Without --replace it stops if the file already has a skeleton. On the template, --replace loses weights painted by hand.

A character is one mesh made around the template's body, in the same pose. Its Part_ vertex groups say which part of the
body each point belongs to (Part_Head, Part_Arm_L...). build.py makes them without the prefix, and this script adds it:
Blender would take a group called Head for the weights of the bone Head.
"""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import body_template as body  # noqa: E402
from body_template import ANKLE, CHIN, ELBOW, HIP, KNEE, SHOULDER, WRIST, smooth  # noqa: E402

TEMPLATE = os.path.abspath(os.path.join(HERE, "../../Assets/Meshes/Characters/Photographer/BodyTemplate.blend"))
FEMALE = TEMPLATE.replace("BodyTemplate", "BodyTemplateFemale")
SKELETON = "HumanSkeleton"
TAG = "Part_"
PARTS = ["Head", "Jaw", "Body"] + [p + s for p in ("Eye", "Arm", "Hand", "Leg") for s in ("_L", "_R")]
MOST_BONES = 4      # per point, the limit of Unity


def unit(v):
    return np.asarray(v, dtype=float) / np.linalg.norm(v)


# ---------------------------------------------------------------- bones
# Names are the ones of Mixamo without its prefix. Unity recognizes them, and Blender mirrors poses between Left and Right.

FRONT = np.array([0, -1.0, 0])
UPPER, LOWER = unit(ELBOW - SHOULDER), unit(WRIST - ELBOW)
BACK_OF_HAND = np.cross(FRONT, LOWER)
BACK_OF_HAND = unit(BACK_OF_HAND) * np.sign(BACK_OF_HAND[2])
BALL_OF_FOOT = np.array([ANKLE[0] + 0.004, -0.095, 0.022])
TIP_OF_FOOT = np.array([ANKLE[0] + 0.010, -0.168, 0.018])


def finger(off, length):
    """Root, middle and tip of a finger of the left hand, as body_template.body_part() makes them."""
    root = WRIST + LOWER * 0.098 + FRONT * off
    along = LOWER + FRONT * off * 2.6
    return [root + along * length * t - BACK_OF_HAND * 0.016 * t * t for t in (0.0, 0.52, 1.0)]


THUMB_WAY = unit(FRONT * 0.80 + LOWER * 0.62 - BACK_OF_HAND * 0.18)
DIGITS = {
    "Thumb": [WRIST + LOWER * 0.078 + FRONT * 0.045 + THUMB_WAY * d for d in (-0.006, 0.034, 0.070)],
    "Index": finger(0.034, 0.070),
    "Middle": finger(0.0, 0.078),
    "Ring": finger(-0.034, 0.066),
}
FINGER_RADIUS = 0.0165


def bones():
    """Name, parent, head, tail and where its Z points. Bending a joint turns it around its X."""
    back = (0, 1, 0)
    spine = [("Hips", .620, .006), ("Spine", .710, .004), ("Spine1", .815, .000), ("Spine2", .930, .002),
             ("Neck", 1.125, .012), ("Head", 1.265, .018), (None, 1.685, .018)]
    out = []
    for n, ((name, z, y), (_, top, y_top)) in enumerate(zip(spine, spine[1:])):
        out.append((name, spine[n - 1][0] if n else None, (0, y, z), (0, y_top, top), back))
    eye = np.array([body.EYE[0], body.EYE_Y, CHIN + body.EYE[1]])
    left = [("Eye", "Head", eye, eye + FRONT * 0.06, (0, 0, 1)),
            ("Shoulder", "Spine2", (.025, .008, 1.092), SHOULDER, back),
            ("Arm", "Shoulder", SHOULDER, ELBOW, back),
            ("ForeArm", "Arm", ELBOW, WRIST, back),
            ("Hand", "ForeArm", WRIST, WRIST + LOWER * 0.098, BACK_OF_HAND),
            ("UpLeg", "Hips", HIP, KNEE, back),
            ("Leg", "UpLeg", KNEE, ANKLE, back),
            ("Foot", "Leg", ANKLE, BALL_OF_FOOT, (0, 0, 1)),
            ("ToeBase", "Foot", BALL_OF_FOOT, TIP_OF_FOOT, (0, 0, 1))]
    for name, (a, b, c) in DIGITS.items():
        left.append(("Hand" + name + "1", "Hand", a, b, BACK_OF_HAND))
        left.append(("Hand" + name + "2", "Hand" + name + "1", b, c, BACK_OF_HAND))
    middle = {name for name, *_ in out}
    for side, flip in (("Left", (1, 1, 1)), ("Right", (-1, 1, 1))):
        for name, parent, a, b, z in left:
            out.append((side + name, parent if parent in middle else side + parent, a * np.array(flip), b * np.array(flip),
                        z * np.array(flip)))
    return out


def build_skeleton():
    data = bpy.data.armatures.new(SKELETON)
    skeleton = bpy.data.objects.new(SKELETON, data)
    bpy.context.scene.collection.objects.link(skeleton)
    bpy.context.view_layer.objects.active = skeleton
    bpy.ops.object.mode_set(mode="EDIT")
    groups = {name: data.collections.new(name) for name in ("Body", "Fingers", "Eyes")}
    for name, parent, head, tail, z in bones():
        bone = data.edit_bones.new(name)
        bone.head, bone.tail = head, tail
        bone.align_roll(Vector(z))
        if parent:
            bone.parent = data.edit_bones[parent]
            bone.use_connect = (bone.head - bone.parent.tail).length < 1e-5
        kind = "Eyes" if name.endswith("Eye") else "Fingers" if name[-1] in "12" and "Hand" in name else "Body"
        groups[kind].assign(bone)
    bpy.ops.object.mode_set(mode="OBJECT")
    data.display_type = "STICK"
    skeleton.show_in_front = True
    return skeleton


# ---------------------------------------------------------------- weights of the template

def segment_distance(p, a, b):
    along = b - a
    t = np.clip((p - a) @ along / (along @ along), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * along, axis=1)


def hand_weights(p):
    """For points of the left hand."""
    away = p - (WRIST + LOWER * 0.045)
    box = np.abs(np.column_stack([away @ LOWER, away @ FRONT, away @ BACK_OF_HAND])) - (0.053, 0.047, 0.021)
    gaps = [np.linalg.norm(np.maximum(box, 0), axis=1)]
    for a, b, c in DIGITS.values():
        gaps.append(np.maximum(np.minimum(segment_distance(p, a, b), segment_distance(p, b, c)) - FINGER_RADIUS, 0))
    gaps = np.column_stack(gaps)
    near = np.exp(-(gaps - gaps.min(axis=1, keepdims=True)) / 0.003)
    near /= near.sum(axis=1, keepdims=True)
    out = {"LeftHand": near[:, 0].copy()}
    for n, (name, (a, b, c)) in enumerate(DIGITS.items(), 1):
        root = smooth(-0.010, 0.014, (p - a) @ unit(b - a))
        tip = smooth(-0.012, 0.012, (p - b) @ unit(unit(b - a) + unit(c - b)))
        out["LeftHand"] += near[:, n] * (1 - root)
        out["LeftHand%s1" % name] = near[:, n] * root * (1 - tip)
        out["LeftHand%s2" % name] = near[:, n] * root * tip
    return out


def template_weights(obj, names):
    """A table with a row for each point and a column for each bone."""
    mesh = obj.data
    p = points(mesh)
    tags = part_of(obj)
    table = np.zeros((len(p), len(names)))
    column = {name: n for n, name in enumerate(names)}
    head = np.isin(tags, ("Head", "Jaw"))
    table[head, column["Head"]] = 1
    trunk = tags == "Body"
    z = p[:, 2]

    # Trunk: from bone to bone by height, with the neck going into the head.
    chain = [("Hips", .665), ("Spine", .762), ("Spine1", .872), ("Spine2", .990)]
    levels = np.column_stack([np.interp(z, [h for _, h in chain], np.eye(4)[n]) for n in range(4)])
    neck, skull = smooth(1.110, 1.165, z), smooth(1.215, 1.285, z)
    for n, (name, _) in enumerate(chain):
        table[trunk, column[name]] = (levels[:, n] * (1 - neck))[trunk]
    table[trunk, column["Neck"]] = (neck * (1 - skull))[trunk]
    table[trunk, column["Head"]] = (neck * skull)[trunk]

    for side, name in ((1, "Left"), (-1, "Right")):
        tag = "_L" if side > 0 else "_R"
        q = p * (side, 1, 1)
        table[tags == "Eye" + tag, column[name + "Eye"]] = 1

        def give(rows, amount, share):
            """Takes `amount` of these points from the bones they have and shares it among others."""
            table[rows] *= (1 - amount[rows])[:, None]
            for bone, part in share.items():
                table[rows, column[bone.replace("Left", name)]] += (amount * part)[rows]

        shoulder = 0.75 * smooth(.045, .140, q[:, 0]) * smooth(.985, 1.065, z) * (1 - neck)
        give(trunk, shoulder, {"LeftShoulder": 1.0})

        arm = np.isin(tags, ("Arm" + tag, "Hand" + tag))
        fore = smooth(-.036, .036, (q - ELBOW) @ unit(UPPER + LOWER))
        wrist = smooth(-.024, .020, (q - WRIST) @ LOWER)
        table[arm, column[name + "Arm"]] = (1 - fore)[arm]
        table[arm, column[name + "ForeArm"]] = (fore * (1 - wrist))[arm]
        for bone, part in hand_weights(q).items():
            table[arm, column[bone.replace("Left", name)]] = (fore * wrist * part)[arm]

        # Hips and legs. The fold of the groin climbs outwards, and the crotch belongs to both legs.
        leg = tags == "Leg" + tag
        thigh = smooth(.650, .535, z - .35 * (np.abs(p[:, 0]) - .07)) * smooth(-.022, .022, q[:, 0])
        thigh = np.where(leg & (z < .53), 1, thigh)
        shin, foot = smooth(.387, .303, z), np.maximum(smooth(.120, .068, z), smooth(-.045, -.070, p[:, 1]) * (z < .2))
        toes = smooth(-.070, -.120, p[:, 1])
        table[leg, column["Hips"]] = 1
        give(leg | trunk, thigh, {"LeftUpLeg": 1 - shin, "LeftLeg": shin * (1 - foot), "LeftFoot": shin * foot * (1 - toes),
                                  "LeftToeBase": shin * foot * toes})

    # Soften where the arms and legs leave the trunk. Hands, feet and head stay as they are.
    reach = np.minimum(np.linalg.norm(p - SHOULDER, axis=1), np.linalg.norm(p - SHOULDER * (-1, 1, 1), axis=1))
    soft = (trunk & (z < 1.11)) | (np.char.startswith(tags, "Arm") & (reach < .130)) | \
           (np.char.startswith(tags, "Leg") & (z > .48))
    edges = np.empty(len(mesh.edges) * 2, dtype=np.int32)
    mesh.edges.foreach_get("vertices", edges)
    a, b = edges.reshape(-1, 2).T
    count = np.maximum(np.bincount(np.concatenate([a, b]), minlength=len(p)), 1)[:, None]
    for _ in range(8):
        total = np.zeros_like(table)
        np.add.at(total, a, table[b])
        np.add.at(total, b, table[a])
        table[soft] = (table * 0.5 + total / count * 0.5)[soft]

    # On the neck's side of the joint, the top of the shoulder would sink when the arm goes up. The collarbone takes it.
    for side, name in ((1, "Left"), (-1, "Right")):
        inside = trunk * smooth(1.015, 1.050, z) * smooth(.165, .105, p[:, 0] * side)
        moved = table[:, column[name + "Arm"]] * inside
        table[:, column[name + "Arm"]] -= moved
        table[:, column[name + "Shoulder"]] += moved
    return table


# ---------------------------------------------------------------- weights of a character

def character_weights(obj, template, names):
    """Each point follows the nearest place on the same part of the template's body."""
    p, tags = points(obj.data), part_of(obj)
    q, body_tags, source = points(template.data), part_of(template), read_weights(template, names)
    faces = [tuple(f.vertices) for f in template.data.polygons]
    corners = [Vector(one) for one in q]
    table = np.zeros((len(p), len(names)))
    for tag in sorted(set(tags)):
        rows = np.nonzero(tags == tag)[0]
        if tag in ("Head", "Jaw"):
            table[rows, names.index("Head")] = 1
            continue
        if tag.startswith("Eye"):
            table[rows, names.index("LeftEye" if tag.endswith("_L") else "RightEye")] = 1
            continue
        # A sleeve that hangs next to the trunk must not follow it, and neither leg may follow the other.
        same = [tag] if tag == "Body" else ["Arm" + tag[-2:], "Hand" + tag[-2:]] if tag[:3] in ("Arm", "Han") else [tag]
        mine = [f for f in faces if any(body_tags[i] in same for i in f)]
        tree = BVHTree.FromPolygons(corners, mine)
        for i in rows:
            place, _, face, _ = tree.find_nearest(Vector(p[i]))
            share = poly_3d_calc([corners[k] for k in mine[face]], place)
            table[i] = np.array(share) @ source[list(mine[face])]
    return table


# ---------------------------------------------------------------- Blender

def points(mesh):
    base = mesh.shape_keys.key_blocks[0].data if mesh.shape_keys else mesh.vertices
    out = np.empty(len(mesh.vertices) * 3)
    base.foreach_get("co", out)
    return out.reshape(-1, 3)


def part_of(obj):
    """The part of the body each point belongs to."""
    names = {g.index: g.name[len(TAG):] for g in obj.vertex_groups if g.name.startswith(TAG)}
    out = []
    for v in obj.data.vertices:
        mine = [names[g.group] for g in v.groups if g.group in names]
        if len(mine) != 1:
            sys.exit("%s: point %d is in %d Part_ groups instead of 1" % (obj.name, v.index, len(mine)))
        out.append(mine[0])
    return np.array(out)


def read_weights(obj, names):
    column = {g.index: names.index(g.name) for g in obj.vertex_groups if g.name in names}
    table = np.zeros((len(obj.data.vertices), len(names)))
    for v in obj.data.vertices:
        for g in v.groups:
            if g.group in column:
                table[v.index, column[g.group]] = g.weight
    return table


def write_weights(obj, table, names):
    table = np.where(table < 0.01, 0, table)
    least = np.argsort(-table, axis=1)[:, MOST_BONES:]
    np.put_along_axis(table, least, 0, axis=1)
    table /= table.sum(axis=1, keepdims=True)
    for n, name in enumerate(names):
        group = obj.vertex_groups.new(name=name)
        for i in np.nonzero(table[:, n])[0]:
            group.add([int(i)], float(table[i, n]), "REPLACE")


def the_mesh():
    found = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if len(found) != 1:
        sys.exit("A character is one mesh, but this file has %d" % len(found))
    return found[0]


def clear(obj, replace):
    """Takes the old skeleton away and marks the part groups."""
    old = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    if old and not replace:
        sys.exit("It already has a skeleton. Add --replace to make it again.")
    names = {bone.name for o in old for bone in o.data.bones}
    for group in [g for g in obj.vertex_groups if g.name in names]:
        obj.vertex_groups.remove(group)
    for modifier in [m for m in obj.modifiers if m.type == "ARMATURE"]:
        obj.modifiers.remove(modifier)
    obj.parent = None
    for one in old:
        data = one.data
        bpy.data.objects.remove(one)
        bpy.data.armatures.remove(data)
    for group in obj.vertex_groups:
        if group.name in PARTS:
            group.name = TAG + group.name


def main(args):
    is_template = args[0] == "template"
    path = TEMPLATE if is_template else os.path.abspath(args[0])
    if not is_template and os.path.normcase(path) in (os.path.normcase(TEMPLATE), os.path.normcase(FEMALE)):
        sys.exit("Use the word template for BodyTemplate.blend, and female_template.py for the other one")
    bpy.ops.wm.open_mainfile(filepath=path)
    bpy.context.preferences.filepaths.save_version = 0
    if bpy.context.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    obj = the_mesh()
    clear(obj, "--replace" in args)
    if is_template:
        skeleton = build_skeleton()
        names = [bone.name for bone in skeleton.data.bones]
        table = template_weights(obj, names)
    else:
        with bpy.data.libraries.load(FEMALE if "--female" in args else TEMPLATE) as (there, here):
            here.objects = list(there.objects)
        skeleton = next(o for o in here.objects if o.type == "ARMATURE")
        template = next(o for o in here.objects if o.type == "MESH")
        bpy.context.scene.collection.objects.link(skeleton)
        names = [bone.name for bone in skeleton.data.bones]
        table = character_weights(obj, template, names)
        bpy.data.objects.remove(template)
    write_weights(obj, table, names)
    obj.parent = skeleton
    obj.modifiers.new("Skeleton", "ARMATURE").object = skeleton
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_mainfile()
    print("RIGGED", obj.name, len(names), "bones", len(obj.data.vertices), "points")


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
