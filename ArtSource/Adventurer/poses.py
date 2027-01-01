"""Takes a picture of a rigged character in some poses, to check a new one. It doesn't change the .blend file.

  blender -b --factory-startup -P ArtSource/Adventurer/poses.py -- FILE.blend PICTURE.png [t_pose dance ...] [--turn DEGREES]

A pose says where bones point, seen by the character: x to their left, y up, z forward. A fourth number turns the bone
around itself, in degrees. Bones that aren't named keep following their parent. "Hips" can also move, in meters.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

TILE = (640, 800)
FIST = {"HandIndex1": 60, "HandIndex2": 80, "HandMiddle1": 60, "HandMiddle2": 80, "HandRing1": 60, "HandRing2": 80,
        "HandThumb2": 35}
POSES = {
    "rest": {},
    "t_pose": {"aim": {"LeftArm": (1, 0, 0), "LeftForeArm": (1, 0, 0), "LeftHand": (1, 0, 0),
                       "RightArm": (-1, 0, 0), "RightForeArm": (-1, 0, 0), "RightHand": (-1, 0, 0)}},
    # One arm points at the sky and the other fist is at the hip, over one bent knee.
    "dance": {
        "move": (-0.055, -0.018, 0),
        "aim": {"Hips": (0.16, 1, 0.02, -14), "Spine": (0.02, 1, 0.02, 4), "Spine1": (-0.10, 1, 0.0, 8),
                "Spine2": (-0.16, 1, 0.0, 10), "Neck": (-0.02, 1, 0.04), "Head": (0.12, 1, 0.0, 14),
                "LeftShoulder": (1, 0.35, 0), "LeftArm": (0.80, 0.80, 0.18), "LeftForeArm": (0.66, 1, 0.20),
                "LeftHand": (0.62, 1, 0.20),
                "RightArm": (-0.95, -0.62, -0.30), "RightForeArm": (0.62, -0.62, 0.52), "RightHand": (0.75, -0.45, 0.35),
                "RightUpLeg": (-0.16, -1, 0.02), "RightLeg": (-0.02, -1, -0.08), "RightFoot": (-0.25, -0.55, 1),
                "LeftUpLeg": (0.45, -1, 0.30), "LeftLeg": (0.10, -1, -0.28), "LeftFoot": (0.45, -0.57, 0.85),
                "LeftToeBase": (0.45, -0.03, 0.85)},
        "bend": {**{"Right" + k: v for k, v in FIST.items()},
                 **{"Left" + k: v for k, v in FIST.items() if "Index" not in k}},
        "look": (0.35, 0.25),
        "face": {"Calm": 0.35},
    },
    # Harder than anything in the game, to find weights that are wrong.
    "crouch": {
        "move": (0, -0.27, -0.06),
        "aim": {"Hips": (0, 1, 0.35), "Spine": (0, 1, 0.45), "Spine1": (0, 1, 0.5), "Spine2": (0, 1, 0.45), "Neck": (0, 1, 0.2),
                "Head": (0, 1, 0),
                "LeftUpLeg": (0.25, -0.15, 1), "LeftLeg": (0, -1, -0.55), "LeftFoot": (0.1, -0.65, 1),
                "RightUpLeg": (-0.25, -0.15, 1), "RightLeg": (0, -1, -0.55), "RightFoot": (-0.1, -0.65, 1),
                "LeftArm": (0.4, -0.7, 0.6), "LeftForeArm": (-0.3, 0.9, 0.8), "LeftHand": (-0.3, 0.9, 0.8),
                "RightArm": (-0.4, -0.7, 0.6), "RightForeArm": (0.3, 0.9, 0.8), "RightHand": (0.3, 0.9, 0.8)},
        "face": {"Fear": 1},
    },
    "arms_up": {
        "aim": {"LeftShoulder": (1, 0.6, 0), "LeftArm": (0.25, 1, 0), "LeftForeArm": (0.1, 1, 0), "LeftHand": (0.1, 1, 0),
                "RightShoulder": (-1, 0.3, 0), "RightArm": (-0.5, -0.1, 1), "RightForeArm": (0.8, 0.1, 1),
                "RightHand": (0.8, 0.1, 1), "Head": (0.35, 1, 0, 45),
                "LeftUpLeg": (0.9, -1, 0), "RightUpLeg": (0, -0.4, -1), "RightLeg": (0, -0.3, -1)},
        "bend": {k: v for n in ("Left", "Right") for k, v in ((n + f, a) for f, a in FIST.items())},
        "face": {"Blink_L": 1, "MouthClosed": 1},
    },
}


def to_blender(v):
    return Vector((v[0], -v[2], v[1]))


def apply(skeleton, body, pose):
    layer = bpy.context.view_layer
    for bone in skeleton.pose.bones:
        bone.matrix_basis = Matrix()
    for key in body.data.shape_keys.key_blocks[1:] if body.data.shape_keys else ():
        key.value = pose.get("face", {}).get(key.name, 0)
    layer.update()
    for bone in skeleton.pose.bones:        # parents come before their children
        old = bone.matrix.copy()
        turn, place = Quaternion(), old.to_translation()
        if bone.name in pose.get("aim", {}):
            want = pose["aim"][bone.name]
            way = to_blender(want).normalized()
            turn = old.to_3x3().col[1].rotation_difference(way)
            if len(want) > 3:
                turn = Quaternion(way, math.radians(want[3])) @ turn
        elif bone.name in pose.get("bend", {}):
            turn = Quaternion(old.to_3x3().col[0], -math.radians(pose["bend"][bone.name]))
        elif bone.name.endswith("Eye") and "look" in pose:
            side, up = pose["look"]
            turn = old.to_3x3().col[1].rotation_difference(
                (old.to_3x3().col[1] + bone.parent.matrix.to_3x3() @ Vector((-side, up, 0))).normalized())
        else:
            continue
        if bone.name == "Hips":
            place = place + to_blender(pose.get("move", (0, 0, 0)))
        bone.matrix = Matrix.Translation(place) @ turn.to_matrix().to_4x4() @ old.to_3x3().to_4x4()
        layer.update()


def studio(turn):
    scene = bpy.context.scene
    world = bpy.data.worlds.new("Studio")
    scene.world = world
    world.use_nodes = True
    back = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    back.inputs[0].default_value = (0.16, 0.19, 0.17, 1)
    back.inputs[1].default_value = 1.0
    for spin, tilt, power, size in ((-35, 50, 3.2, 0.2), (70, 65, 1.0, 0.6), (165, 45, 2.5, 0.2)):
        light = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
        light.data.energy, light.data.angle = power, size
        light.rotation_euler = (math.radians(tilt), 0, math.radians(spin))
        scene.collection.objects.link(light)
    ground = bpy.data.meshes.new("Ground")
    ground.from_pydata([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [], [(0, 1, 2, 3)])
    paint = bpy.data.materials.new("Ground")
    paint.use_nodes = True
    shader = next(n for n in paint.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (0.16, 0.19, 0.17, 1)
    shader.inputs["Roughness"].default_value = 1
    ground.materials.append(paint)
    scene.collection.objects.link(bpy.data.objects.new("Ground", ground))
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.lens = 70
    a = math.radians(turn)
    middle = Vector((0, 0, 0.93))
    camera.location = middle + Vector((math.sin(a) * 5.0, -math.cos(a) * 5.0, 0.25))
    camera.rotation_euler = (middle - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = TILE
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "AgX"


def main(args):
    turn = 0.0
    if "--turn" in args:
        n = args.index("--turn")
        turn = float(args[n + 1])
        del args[n:n + 2]
    path, picture = (os.path.abspath(one) for one in args[:2])
    names = args[2:] or ["t_pose", "dance"]
    bpy.ops.wm.open_mainfile(filepath=path)
    scene = bpy.context.scene
    skeleton = next(o for o in scene.objects if o.type == "ARMATURE")
    meshes = [o for o in scene.objects if o.type == "MESH"]
    body = next((o for o in meshes if o.name.endswith("_LOD0")), meshes[0])
    for one in meshes:      # not the levels of detail for far away
        one.hide_render = one is not body
    studio(turn)
    sheet = bpy.data.images.new("Sheet", TILE[0] * len(names), TILE[1])
    import numpy as np
    whole = np.zeros((TILE[1], TILE[0] * len(names), 4), dtype=np.float32)
    part = picture + ".part.png"
    for n, name in enumerate(names):
        apply(skeleton, body, POSES[name])
        scene.render.filepath = part
        bpy.ops.render.render(write_still=True)
        tile = bpy.data.images.load(part)
        pixels = np.empty(TILE[0] * TILE[1] * 4, dtype=np.float32)
        tile.pixels.foreach_get(pixels)
        whole[:, n * TILE[0]:(n + 1) * TILE[0]] = pixels.reshape(TILE[1], TILE[0], 4)
        bpy.data.images.remove(tile)
    os.remove(part)
    sheet.pixels.foreach_set(whole.ravel())
    sheet.filepath_raw = picture
    sheet.file_format = "PNG"
    sheet.save()


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
