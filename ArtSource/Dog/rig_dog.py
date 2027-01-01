"""Gives Bigfoot's dog a skeleton and its animations, and drops its heaviest level of detail, that looked exactly like the next one.

Run headless from the repository root:
  blender -b Assets/Meshes/Characters/dog.blend -P ArtSource/Dog/rig_dog.py -- [--keep-weights] [--out FILE] [--render FOLDER]

Unity reads one timeline from a .blend, so every clip of moves.py lies there after the one before it, with a marker where it begins.
Assets/Meshes/Characters/dog_clips.json tells BlendImport.cs where they are. Running it again makes the animations again, and with
--keep-weights it leaves the skin as it was painted by hand.
"""
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Things"), os.path.join(HERE, "..", "Forest")]
import moves  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SKELETON = "DogSkeleton"
MOUTH = Vector((0, -.243, .4405)), Vector((0, -.330, .4365))    # its corners and its front, from dog_shape.py

# Every bone: its parent, where it begins and where it ends. Those of the left side have a twin.
BONES = {
    "Hips": (None, (0, .185, .300), (0, .090, .285)),
    "Spine": ("Hips", (0, .090, .285), (0, -.020, .280)),
    "Chest": ("Spine", (0, -.020, .280), (0, -.135, .305)),
    "Neck": ("Chest", (0, -.135, .305), (0, -.172, .405)),
    "Head": ("Neck", (0, -.172, .405), (0, -.265, .455)),
    "Jaw": ("Head", (0, -.240, .4405), (0, -.318, .428)),
    "EarL": ("Head", (.050, -.185, .490), (.140, -.205, .505)),
    "Tail1": ("Hips", (0, .190, .335), (0, .218, .395)),
    "Tail2": ("Tail1", (0, .218, .395), (0, .190, .438)),
    "Tail3": ("Tail2", (0, .190, .438), (0, .135, .435)),
    "Tail4": ("Tail3", (0, .135, .435), (0, .095, .380)),
    "FrontUpL": ("Chest", (.060, -.140, .270), (.068, -.142, .160)),
    "FrontLowL": ("FrontUpL", (.068, -.142, .160), (.072, -.168, .055)),
    "FrontPawL": ("FrontLowL", (.072, -.168, .055), (.073, -.215, .018)),
    "BackUpL": ("Hips", (.060, .160, .270), (.076, .148, .175)),
    "BackLowL": ("BackUpL", (.076, .148, .175), (.083, .210, .085)),
    "BackPawL": ("BackLowL", (.083, .210, .085), (.083, .178, .016)),
}
BONES = {name: one for left, (parent, a, b) in BONES.items() for name, one in (
    [(left, (parent, a, b))] + ([(left[:-1] + "R", (parent[:-1] + "R" if parent.endswith("L") else parent, (-a[0], *a[1:]), (-b[0], *b[1:])))] if left.endswith("L") and left != "L" else []))}
LEGS = {"FrontL": 1, "FrontR": 1, "BackL": -1, "BackR": -1}     # the way their middle joint bends: 1 is back


def skeleton():
    old = bpy.data.objects.get(SKELETON)
    if old:
        bpy.data.objects.remove(old)
    obj = bpy.data.objects.new(SKELETON, bpy.data.armatures.new(SKELETON))
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, a, b) in BONES.items():
        bone = obj.data.edit_bones.new(name)
        bone.head, bone.tail, bone.roll = a, b, 0
        if parent:
            bone.parent = obj.data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.show_in_front = True
    return obj


# ---------------------------------------------------------------- skin

def islands(mesh):
    parent = list(range(len(mesh.vertices)))

    def first(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for edge in mesh.edges:
        parent[first(edge.vertices[0])] = first(edge.vertices[1])
    return np.array([first(i) for i in range(len(parent))])


def points(mesh):
    a = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def heat(source, bones):
    """Blender's own weights for the skin of the best level: how much each bone warms each point."""
    part = islands(source.data)
    main = np.bincount(part).argmax()
    bm = bmesh.new()
    bm.from_mesh(source.data)
    bm.verts.ensure_lookup_table()
    # The weights of an earlier run.
    if bm.verts.layers.deform.active:
        bm.verts.layers.deform.remove(bm.verts.layers.deform.active)
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.flatnonzero(part != main)], context="VERTS")
    mesh = bpy.data.meshes.new("Skin")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Skin", mesh)
    bpy.context.scene.collection.objects.link(obj)
    for one in bpy.context.selected_objects:
        one.select_set(False)
    obj.select_set(True)
    bones.select_set(True)
    bpy.context.view_layer.objects.active = bones
    jaw = bones.data.bones["Jaw"]
    jaw.use_deform = False      # it gets its own, because both lips touch
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    jaw.use_deform = True
    names = [g.name for g in obj.vertex_groups]
    weights = np.zeros((len(mesh.vertices), len(names)))
    for v in mesh.vertices:
        for g in v.groups:
            weights[v.index, g.group] = g.weight
    if (weights.sum(1) < .01).sum() > len(weights) * .01:
        raise SystemExit("Too many points without a bone: " + str((weights.sum(1) < .01).sum()))
    weights /= np.maximum(weights.sum(1, keepdims=True), 1e-6)
    tree = BVHTree.FromPolygons([v.co for v in mesh.vertices], [tuple(f.vertices) for f in mesh.polygons])
    faces = [tuple(f.vertices) for f in mesh.polygons]
    at = [v.co.copy() for v in mesh.vertices]
    bpy.data.objects.remove(obj)

    def near(p):
        place, _, face, _ = tree.find_nearest(Vector(p))
        corners = faces[face]
        share = np.array(poly_3d_calc([at[i] for i in corners], place))
        return share @ weights[list(corners)]

    return names, near


def dress(obj, names, near, bones, opens):
    obj.vertex_groups.clear()
    groups = {name: obj.vertex_groups.new(name=name) for name in [*names, "Jaw"]}
    mesh = obj.data
    at, part = points(mesh), islands(mesh)
    main = np.bincount(part).argmax()
    # Which lip each point belongs to: its faces are all above or all below the cut.
    along = (MOUTH[1] - MOUTH[0]).normalized()
    up = along.cross(Vector((1, 0, 0)))
    up = up if up.z > 0 else -up
    level, count = np.zeros(len(at)), np.zeros(len(at))
    for f in mesh.polygons:
        h = (f.center - MOUTH[0]).dot(up)
        for i in f.vertices:
            level[i] += h
            count[i] += 1
    level /= np.maximum(count, 1)
    for one in np.unique(part):
        own = np.flatnonzero(part == one)
        middle = at[own].mean(0)
        size = np.ptp(at[own], axis=0)
        tongue = one != main and abs(middle[0]) < .004 and -.285 < middle[1] < -.262 and .425 < middle[2] < .437
        # Small things don't bend. The collar does a little, with the neck.
        whole = None if one == main or size[0] > .1 else near(middle)
        for i in own:
            weights = near(at[i]) if whole is None else whole
            jaw = 1.0 if tongue else 0.0
            if one == main and opens and level[i] < -1e-5:
                t = (Vector(at[i]) - MOUTH[0]).dot(along)
                jaw = moves.smooth(-.004, .020, t) * moves.smooth(.075, .050, abs(at[i][0]) * 1.0) if at[i][2] > .385 else 0
            strongest = np.argsort(weights)[::-1][:4 if not jaw else 3]
            total = weights[strongest].sum()
            for k in strongest:
                share = weights[k] / total * (1 - jaw)
                if share > .004:
                    groups[names[k]].add([int(i)], share, "REPLACE")
            if jaw > .004:
                groups["Jaw"].add([int(i)], jaw, "REPLACE")
    for modifier in list(obj.modifiers):
        obj.modifiers.remove(modifier)
    obj.parent = bones
    obj.matrix_parent_inverse = Matrix.Identity(4)
    obj.modifiers.new("Armature", "ARMATURE").object = bones


# ---------------------------------------------------------------- moves

def turned(angles):
    return Euler([math.radians(a) for a in angles], "XYZ").to_matrix()


def solve(pose, rest):
    """Where every bone is, from what a clip asks for."""
    heads = {name: Vector(a) for name, (_, a, _) in BONES.items()}
    tails = {name: Vector(b) for name, (_, _, b) in BONES.items()}
    way, place = {}, {}

    def put(name, turn, at=None):
        parent = BONES[name][0]
        place[name] = at if at is not None else place[parent] + way[parent] @ (heads[name] - heads[parent])
        way[name] = turn

    for name, (parent, _, _) in BONES.items():
        if name.startswith(("Front", "Back")):
            continue
        own = turned(pose.turn.get(name, (0, 0, 0)))
        if parent:
            put(name, way[parent] @ own)
        else:
            put(name, own, heads[name] + Vector(pose.hips))
    short = 0.0
    for leg, back in LEGS.items():
        upper, lower, paw = (leg[:-1] + middle + leg[-1] for middle in ("Up", "Low", "Paw"))
        x, y, z, pitch = pose.paws[leg]
        foot = turned((pitch, 0, 0))
        # The paw turns around its toes, and the ankle follows.
        ankle = tails[paw] + Vector((x, y, z)) + foot @ (heads[paw] - tails[paw])
        parent = BONES[upper][0]
        root = place[parent] + way[parent] @ (heads[upper] - heads[parent])
        a, b = (tails[upper] - heads[upper]).length, (tails[lower] - heads[lower]).length
        line = ankle - root
        far = min(line.length, (a + b) * .999)
        short = max(short, line.length - far)
        line.normalize()
        bend = Vector((0, back, 0)) + Vector((.0, 0, 0))
        bend = (bend - line * bend.dot(line)).normalized()
        cos = min(max((a * a + far * far - b * b) / (2 * a * far), -1), 1)
        knee = root + line * (a * cos) + bend * (a * math.sqrt(1 - cos * cos))
        ankle = root + line * far
        put(upper, (tails[upper] - heads[upper]).rotation_difference(knee - root).to_matrix(), root)
        put(lower, (tails[lower] - heads[lower]).rotation_difference(ankle - knee).to_matrix(), knee)
        put(paw, foot, ankle)
    found = {name: Matrix.Translation(place[name]) @ way[name].to_4x4() @ rest[name].to_3x3().to_4x4() for name in BONES}
    return found, short


def animate(bones):
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)
    scene = bpy.context.scene
    scene.render.fps = moves.FPS
    scene.timeline_markers.clear()
    rest = {b.name: b.matrix_local.copy() for b in bones.data.bones}
    bones.animation_data_create().action = bpy.data.actions.new("Dog")
    for bone in bones.pose.bones:
        bone.rotation_mode = "QUATERNION"
    start, clips, last = 1, [], {}
    for name, clip, frames, loops in moves.CLIPS:
        scene.timeline_markers.new(name, frame=start)
        worst = 0
        for frame in range(frames + 1):
            pose = clip((frame % frames if loops else frame) / frames)
            found, short = solve(pose, rest)
            worst = max(worst, short)
            for bone in bones.pose.bones:
                parent = BONES[bone.name][0]
                before = found[parent] @ rest[parent].inverted() @ rest[bone.name] if parent else rest[bone.name]
                basis = before.inverted() @ found[bone.name]
                turn = basis.to_quaternion()
                if bone.name in last and last[bone.name].dot(turn) < 0:
                    turn.negate()
                last[bone.name] = turn
                bone.rotation_quaternion = turn
                bone.keyframe_insert("rotation_quaternion", frame=start + frame)
                if not parent:
                    bone.location = basis.to_translation()
                    bone.keyframe_insert("location", frame=start + frame)
        print(f"OUT {name}: frames {start} to {start + frames}, a leg is {worst * 1000:.0f} mm too short at worst")
        clips.append({"name": name, "first": start, "last": start + frames, "loops": loops, "stride": round(moves.STRIDES.get(name, 0), 3)})
        start += frames + 1 + moves.GAP
    scene.frame_start, scene.frame_end = 1, clips[-1]["last"]
    scene.frame_set(1)
    return clips


def sheet(folder, clips):
    """A few moments of every clip, to look at them."""
    import looks
    scene = bpy.context.scene
    for one in bpy.data.objects:
        one.hide_render = one.type == "MESH" and one.name != "Dog_LOD0"
    looks.light(scene, 2.6)
    looks.camera(scene, 300, 260)
    only = [one for one in ARGS if one in {c["name"] for c in clips}]
    for clip in clips:
        if only and clip["name"] not in only:
            continue
        for k in range(6):
            scene.frame_set(round(clip["first"] + (clip["last"] - clip["first"]) * k / 6))
            looks.shoot(os.path.join(folder, f"dog-{clip['name']}-{k}.png"), (1.25, -.75, .50), (0, -.03, .27), 62)


def main():
    bpy.context.scene.frame_set(1)
    for obj in bpy.data.objects:
        obj.hide_set(False)
        obj.hide_viewport = False
    levels = sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)
    if "--keep-weights" in ARGS:
        bones = bpy.data.objects[SKELETON]
    else:
        bones = skeleton()
        names, near = heat(levels[0], bones)
        if len(levels) == 5:
            bpy.data.objects.remove(levels.pop(0))
            for number, obj in enumerate(levels):
                obj.name = obj.data.name = f"Dog_LOD{number}"
        for number, obj in enumerate(levels):
            dress(obj, names, near, bones, number == 0)
    clips = animate(bones)
    print("OUT triangles", [sum(len(p.vertices) - 2 for p in obj.data.polygons) for obj in levels])
    if "--render" in ARGS:
        sheet(ARGS[ARGS.index("--render") + 1], clips)
        return
    for number, obj in enumerate(levels):
        obj.hide_set(number > 0)
        obj.hide_render = number > 0
    with open(os.path.join(ROOT, "Assets", "Meshes", "Characters", "dog_clips.json"), "w", encoding="utf-8", newline="\n") as file:
        json.dump({"take": bpy.context.scene.name, "clips": clips}, file, indent=1)
        file.write("\n")
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.preferences.filepaths.save_version = 0
    out = ARGS[ARGS.index("--out") + 1] if "--out" in ARGS else bpy.data.filepath
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)


main()
