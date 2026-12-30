"""Takes pictures of dog.blend, through the two cameras of reference.jpg and from other sides.

  blender -b FOLDER/dog.blend -P ArtSource/Dog/render_dog.py -- OUT_FOLDER VIEW [VIEW ...]
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import dog_shape as ds  # noqa: E402

OUT, *VIEWS = sys.argv[sys.argv.index("--") + 1:]
# Other levels of detail: --levels 1234
LEVELS = VIEWS.pop(VIEWS.index("--levels") + 1) if "--levels" in VIEWS else "0"
VIEWS = [one for one in VIEWS if one != "--levels"]
# Box of the photo in pixels and how much bigger it is drawn.
PHOTO = {"side": (ds.SIDE, (640, 90, 1270, 690), 1.5), "front": (ds.FRONT, (130, 90, 490, 690), 1.5),
         "headside": (ds.SIDE, (1000, 95, 1260, 325), 4), "headfront": (ds.FRONT, (180, 100, 490, 330), 4),
         "chest": (ds.FRONT, (200, 260, 430, 480), 4)}
# Where the camera is, what it looks at, height of the picture in meters.
FREE = {"bark": ((-0.62, -1.5, 0.52), (0, -0.21, 0.445), 0.24), "left": ((1.9, -0.9, 0.55), (0, -0.05, 0.27), 0.66), "back": ((-0.9, 1.9, 0.8), (0, 0, 0.27), 0.66), "tag": ((-0.25, -1.6, 0.42), (0, -0.2, 0.36), 0.20),
        "top": ((-0.8, -1.2, 1.5), (0, -0.02, 0.27), 0.66), "below": ((-0.8, -1.5, -0.6), (0, 0, 0.25), 0.62)}


def open_jaw(dog, angle=24):
    """Only for a picture: turns everything below the cut of the mouth, as the bone of the jaw will do."""
    mesh = dog.data
    p = np.empty(len(mesh.vertices) * 3, dtype=np.float32)
    mesh.vertices.foreach_get("co", p)
    p = p.reshape(-1, 3).astype(float)
    along = ds.normalize(ds.MOUTH_TIP - ds.MOUTH_CORNER)
    up = np.cross(along, ds.v(1, 0, 0))
    up *= np.sign(up[2])
    part = [d.value for d in mesh.attributes["part"].data]
    level, count = np.zeros(len(p)), np.zeros(len(p))
    skin = np.zeros(len(p), dtype=bool)
    for f in mesh.polygons:
        if part[f.index] in (0, 1, 2):
            side = -1 if part[f.index] == 2 else (np.array(f.center) - ds.MOUTH_CORNER) @ up
            for i in f.vertices:
                level[i] += side
                count[i] += 1
                skin[i] = True
    q = p - ds.MOUTH_CORNER
    much = ds.smoothstep(-0.012, 0.022, q @ along) * (level < 0) * skin * (p[:, 1] < -0.2) * ds.smoothstep(-0.075, -0.045, q[:, 2])
    a = np.radians(angle) * much
    y, z = q[:, 1] * np.cos(a) - q[:, 2] * np.sin(a), q[:, 1] * np.sin(a) + q[:, 2] * np.cos(a)
    p[:, 1], p[:, 2] = ds.MOUTH_CORNER[1] + y, ds.MOUTH_CORNER[2] + z
    mesh.vertices.foreach_set("co", p.astype(np.float32).ravel())
    mesh.update()


def main():
    scene = bpy.context.scene
    dog = bpy.data.objects["Dog_LOD0"]
    dogs = {o.name[-1]: o for o in bpy.data.objects}
    scene.world = bpy.data.worlds.new("World")
    scene.world.node_tree.nodes.clear()
    nodes = scene.world.node_tree.nodes
    back, out = nodes.new("ShaderNodeBackground"), nodes.new("ShaderNodeOutputWorld")
    back.inputs[0].default_value, back.inputs[1].default_value = (0.80, 0.80, 0.78, 1), 0.55
    scene.world.node_tree.links.new(back.outputs[0], out.inputs[0])
    for energy, size, place in ((34, 0.9, (-1.3, -0.7, 1.7)), (6, 2.0, (1.6, -1.6, 0.9))):
        light = bpy.data.lights.new("Light", "AREA")
        light.energy, light.size = energy, size
        o = bpy.data.objects.new("Light", light)
        o.location = place
        o.rotation_euler = (Vector((0, 0, 0.25)) - Vector(place)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(o)
    if "below" not in VIEWS:
        mesh = bpy.data.meshes.new("Floor")
        # A floor that turns into the wall behind, like in the photo.
        turns, profile = 48, [(0, 0), (1.2, 0), (1.8, 0.05), (2.3, 0.25), (2.6, 0.6), (2.75, 1.2), (2.8, 6)]
        points = [(d * math.cos(2 * math.pi * k / turns), d * math.sin(2 * math.pi * k / turns), z) for d, z in profile for k in range(turns)]
        faces = [(n * turns + k, n * turns + (k + 1) % turns, (n + 1) * turns + (k + 1) % turns, (n + 1) * turns + k)
                 for n in range(len(profile) - 1) for k in range(turns)]
        mesh.from_pydata(points, [], [f[::-1] for f in faces])
        mesh.polygons.foreach_set("use_smooth", [True] * len(faces))
        floor = bpy.data.objects.new("Floor", mesh)
        mat = bpy.data.materials.new("Floor")
        shader = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value, shader.inputs["Roughness"].default_value = (0.80, 0.79, 0.77, 1), 1
        mat.use_backface_culling = True
        mesh.materials.append(mat)
        scene.collection.objects.link(floor)
    if "--gray" in VIEWS:
        VIEWS.remove("--gray")
        mat = bpy.data.materials.new("Gray")
        next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.5, 0.5, 0.5, 1)
        dog.data.materials[0] = mat
    if "bark" in VIEWS:
        open_jaw(dog)
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 24
    scene.view_settings.view_transform = "Standard"
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    for view in VIEWS:
        if view in PHOTO:
            camera, box, zoom = PHOTO[view]
            _, _, distance, cx, cy, scale = camera
            away, right, up = ds.camera_axes(camera)
            eye = ds.TARGET + away * distance
            w, h = box[2] - box[0], box[3] - box[1]
            cam.data.sensor_fit, cam.data.sensor_width = "HORIZONTAL", 36
            # The photo's scale is in pixels per meter at the target, so the lens also depends on the distance.
            cam.data.lens = 36 * (scale * distance) / w
            cam.data.shift_x = ((box[0] + box[2]) / 2 - cx) / w
            cam.data.shift_y = (cy - (box[1] + box[3]) / 2) / w
        else:
            eye, target, tall = (np.array(a, dtype=float) for a in FREE[view])
            away = ds.normalize(eye - target)
            right = ds.normalize(np.cross(ds.v(0, 0, 1), away))
            up = np.cross(away, right)
            w, h, zoom = 900, 800, 1
            cam.data.shift_x = cam.data.shift_y = 0
            cam.data.sensor_fit = "VERTICAL"
            cam.data.sensor_height = 24
            cam.data.lens = 24 * np.linalg.norm(eye - target) / float(tall)
        m = Matrix.Identity(4)
        for i in range(3):
            m[i][0], m[i][1], m[i][2], m[i][3] = right[i], up[i], away[i], eye[i]
        cam.matrix_world = m
        cam.data.clip_start = 0.05
        scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = int(w * zoom), int(h * zoom), 100
        for level in LEVELS:
            for n, o in dogs.items():
                o.hide_render = n != level
            scene.render.filepath = os.path.join(OUT, view + level.strip("0") + ".png")
            bpy.ops.render.render(write_still=True)
            print("took", view, level, flush=True)


main()
