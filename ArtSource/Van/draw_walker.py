"""Draws Bigfoot's silhouette for the side of the van, from his own model: the famous step with his head turned to the camera.

Run headless from the repository root, and then paint_van.py:
  blender -b Assets/Meshes/Characters/BigFoot/BigFoot.blend -P ArtSource/Van/draw_walker.py
"""
import math
import os

import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))


def turn(skeleton, bone, axis, degrees):
    """Turns a bone around an axis of the world that goes through its head."""
    bpy.context.view_layer.update()
    one = skeleton.pose.bones["mixamorig:" + bone]
    world = skeleton.matrix_world @ one.matrix
    at = world.translation.copy()
    spin = Matrix.Translation(at) @ Matrix.Rotation(math.radians(degrees), 4, axis) @ Matrix.Translation(-at)
    one.matrix = skeleton.matrix_world.inverted() @ spin @ world


skeleton = next(o for o in bpy.data.objects if o.type == "ARMATURE")
for side, way in (("Left", 1), ("Right", -1)):
    turn(skeleton, side + "Arm", "Y", 74 * way)
    turn(skeleton, side + "Arm", "X", 48 * way)
    turn(skeleton, side + "ForeArm", "X", -14)
    turn(skeleton, side + "UpLeg", "X", -34 * way)
turn(skeleton, "RightLeg", "X", 34)
turn(skeleton, "LeftLeg", "X", 6)
turn(skeleton, "RightFoot", "X", 10)
turn(skeleton, "Spine", "X", 9)
turn(skeleton, "Head", "Z", 42)
for obj in list(bpy.data.objects):
    if obj.type in ("LIGHT", "CAMERA"):
        bpy.data.objects.remove(obj)
    else:
        obj.hide_render = obj.name != "BigFoot_LOD1"
scene = bpy.context.scene
camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
scene.collection.objects.link(camera)
scene.camera = camera
camera.data.type, camera.data.ortho_scale = "ORTHO", 3.3
camera.location, camera.rotation_euler = (12, 0, 1.5), (math.pi / 2, 0, math.pi / 2)
scene.render.engine = "BLENDER_EEVEE"
scene.render.film_transparent = True
scene.render.resolution_x = scene.render.resolution_y = 320
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.render.filepath = os.path.join(HERE, "walker.png")
bpy.ops.render.render(write_still=True)
