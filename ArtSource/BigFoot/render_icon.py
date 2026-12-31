"""Renders the icon of the game: Bigfoot's head on a transparent background.

Run headless from the repository root:
  blender -b --factory-startup -P ArtSource/BigFoot/render_icon.py -- [--out FILE] [--size PIXELS] [--samples N]

It only reads BigFoot.blend, and never saves it. The camera moves in or out until the head fills the picture, so the icon
stays well framed if his model changes. The lights are placed from the camera, so they stay the same from any angle.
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

from expressions import islands  # noqa: E402
from shapes import linear  # noqa: E402

ROOT = os.path.join(HERE, "..", "..")
MODEL = os.path.join(ROOT, "Assets", "Meshes", "Characters", "BigFoot", "BigFoot.blend")
ICON = os.path.join(ROOT, "Assets", "Textures", "Icon", "GameIcon.png")

LOOK = {
    "expression": {"Mad": 1.0},
    "turn": 21,         # degrees around him, 0 is his front
    "height": -2,       # degrees above his eyes
    "roll": -9,         # degrees that the head leans in the picture
    "distance": 2.5,    # meters. Closer makes his muzzle bigger
    "margin": 0.045,    # empty share of the picture at each side
}
BEARD = 2.15            # height in meters. The locks that begin lower, on his chest, are left out
MIDDLE = Vector((0, -0.10, 2.55))
# Direction from the head (right, up, towards the camera), watts, size in meters and color.
LIGHTS = {
    "Key": ((-0.70, 0.75, 1.00), 92, 1.0, "FFF1D6"),
    "Fill": ((1.00, -0.30, 0.90), 58, 2.0, "C4D0D6"),
    "Warm rim": ((-0.90, 0.60, -1.00), 290, 0.7, "FFF1D6"),
    "Sky rim": ((0.75, 0.80, -1.15), 420, 0.7, "84D8E6"),
}
AMBIENT = ("C4D0D6", 0.50)


def open_model():
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(MODEL), load_ui=False)
    head = bpy.data.objects["BigFoot_LOD0"]
    for obj in bpy.data.objects:
        obj.hide_render = obj is not head
    head.hide_set(False)
    for obj in bpy.data.objects:
        if obj.type == "ARMATURE":
            obj.data.pose_position = "REST"
    for node in head.data.materials[0].node_tree.nodes:
        if node.type == "TEX_IMAGE" and not os.path.exists(bpy.path.abspath(node.image.filepath)):
            node.image.filepath = "//" + os.path.basename(node.image.filepath.replace("\\", "/"))
    return head


def only_head(obj):
    """Hides everything below his head. The locks that hang from it are whole, so they make the lower edge."""
    mesh = obj.data
    groups = {obj.vertex_groups["mixamorig:" + n].index for n in ("Head", "Neck")}
    weight = np.array([sum(g.weight for g in p.groups if g.group in groups) for p in mesh.vertices])
    p = np.empty(len(weight) * 3)
    mesh.vertices.foreach_get("co", p)
    p = p.reshape(-1, 3)
    # His throat belongs to the body, but it shows between his chin and the locks.
    keep = (weight > 0.5) | (np.abs(p[:, 0]) < 0.33) & (p[:, 1] < 0) & (p[:, 2] > BEARD - 0.05)
    for own in islands(mesh, len(weight)):
        if len(own) < 400:      # a lock, an ear or an eye stays whole or goes
            keep[own] = weight[own].mean() > 0.5 and p[own, 2].max() > BEARD
    group = obj.vertex_groups.new(name="Icon")
    group.add([int(i) for i in np.nonzero(keep)[0]], 1, "REPLACE")
    mask = obj.modifiers.new("Icon", "MASK")
    mask.vertex_group = group.name
    # The fur is open where the body was. Its inside must not be a hole.
    mesh.materials[0].use_backface_culling = False


def express(obj, expression):
    for key in obj.data.shape_keys.key_blocks[1:]:
        key.value = expression.get(key.name, 0)


def shown_points(obj):
    seen = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = seen.to_mesh()
    p = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", p)
    seen.to_mesh_clear()
    return p.reshape(-1, 3) @ np.array(obj.matrix_world.to_3x3()).T + np.array(obj.matrix_world.translation)


def place(obj, matrix):
    if obj.name not in bpy.context.scene.collection.all_objects:
        bpy.context.scene.collection.objects.link(obj)
    obj.matrix_world = matrix


def frame(obj, look):
    """Aims the camera and fits the head in the picture."""
    turn, height = math.radians(look["turn"]), math.radians(look["height"])
    away = Vector((math.sin(turn) * math.cos(height), -math.cos(turn) * math.cos(height), math.sin(height)))
    turned = away.to_track_quat("Z", "Y").to_matrix().to_4x4() @ Matrix.Rotation(math.radians(look["roll"]), 4, "Z")
    matrix = Matrix.Translation(MIDDLE + away * look["distance"]) @ turned
    camera = bpy.data.objects.get("Icon") or bpy.data.objects.new("Icon", bpy.data.cameras.new("Icon"))
    place(camera, matrix)
    bpy.context.scene.camera = camera
    p = shown_points(obj)
    p = np.column_stack([p, np.ones(len(p))]) @ np.array(matrix.inverted()).T
    flat = p[:, :2] / -p[:, 2:3]
    low, high = flat.min(axis=0), flat.max(axis=0)
    width = (high - low).max() / (1 - 2 * look["margin"])
    data = camera.data
    data.sensor_fit, data.sensor_width, data.clip_start = "HORIZONTAL", 36, 0.05
    data.lens = 36 / width
    data.shift_x, data.shift_y = (low + high) / 2 / width
    return matrix


def light(matrix):
    axes = matrix.to_3x3()
    for name, (way, power, size, color) in LIGHTS.items():
        lamp = bpy.data.objects.get(name) or bpy.data.objects.new(name, bpy.data.lights.new(name, "AREA"))
        lamp.data.shape, lamp.data.size = "DISK", size
        lamp.data.energy, lamp.data.color = power, tuple(linear(color))
        away = (axes @ Vector(way)).normalized()
        place(lamp, Matrix.Translation(MIDDLE + away * 2.6) @ away.to_track_quat("Z", "Y").to_matrix().to_4x4())
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.get("Icon") or bpy.data.worlds.new("Icon")
    scene.world.use_nodes = True
    back = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    back.inputs[0].default_value = (*linear(AMBIENT[0]), 1)
    back.inputs[1].default_value = AMBIENT[1]


def settings(size, samples):
    scene = bpy.context.scene
    r = scene.render
    r.engine = "CYCLES"
    scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising = "CPU", samples, True
    r.threads_mode, r.threads = "FIXED", 3
    r.resolution_x = r.resolution_y = size
    r.resolution_percentage = 100
    r.film_transparent = True
    r.use_border = r.use_compositing = r.use_sequencer = False
    r.image_settings.file_format, r.image_settings.color_mode, r.image_settings.color_depth = "PNG", "RGBA", "8"
    # The colors of palette.md as they are, not a photographic look.
    scene.view_settings.view_transform, scene.view_settings.look = "Standard", "None"


def shoot(obj, path, look):
    express(obj, look["expression"])
    light(frame(obj, look))
    bpy.context.scene.render.filepath = os.path.abspath(path)
    bpy.ops.render.render(write_still=True)


def main(args):
    def option(name, default):
        return args[args.index(name) + 1] if name in args else default

    head = open_model()
    only_head(head)
    settings(int(option("--size", 1024)), int(option("--samples", 48)))
    path = option("--out", ICON)
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    shoot(head, path, LOOK)
    print("saved", os.path.abspath(path), flush=True)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
