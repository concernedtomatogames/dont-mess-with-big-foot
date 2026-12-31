"""Makes the .blend files of Bigfoot's home: Cabin, with a second level of detail for far away, Couch, TV and YogurtMachine.

Run headless from the repository root, after paint_home.py:
  blender -b --factory-startup -P ArtSource/Cabin/build_home.py -- [NAME ...] [--force] [--render FOLDER]

The .blend files are meant to be edited by hand later, so it never replaces one it already made unless --force says so. With
--render it only saves pictures of the models.
"""
import json
import math
import os
import sys
import time

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "Forest")]
import cabin  # noqa: E402
import furniture  # noqa: E402
import kit  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
FOLDER = os.path.join(ROOT, "Assets", "Meshes", "Environment")
TEXTURES = os.path.join(FOLDER, "AutumnForest-new-meshes", "Textures")
with open(os.path.join(HERE, "..", "Forest", "palette.json"), encoding="utf-8") as file:
    PALETTE = json.load(file)
PAINTED = {kit.WOOD: ("Cabin", .85), kit.THINGS: ("Furniture", .6), kit.MOSS: ("Grass", .9)}


def linear(name):
    channels = [int(PALETTE[name][i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return (*[c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels], 1)


def picture(tree, name, is_color):
    node = tree.nodes.new("ShaderNodeTexImage")
    node.image = bpy.data.images.load(os.path.join(TEXTURES, "Autumn_" + name + ".png"), check_existing=True)
    if not is_color:
        node.image.colorspace_settings.is_data = True
    return node


def material(name):
    """Looks in Blender almost like PaintedModel.shader in Unity."""
    made = bpy.data.materials.get(name)
    if made:
        return made
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    tree = made.node_tree
    shader = next(node for node in tree.nodes if node.type == "BSDF_PRINCIPLED")
    if name not in PAINTED:
        shader.inputs["Base Color"].default_value = linear("yogurt" if name == kit.YOGURT else "horizon")
        shader.inputs["Roughness"].default_value = .35 if name == kit.YOGURT else .1
        shader.inputs["Alpha"].default_value = 1 if name == kit.YOGURT else .22
        return made
    texture, roughness = PAINTED[name]
    shader.inputs["Roughness"].default_value = roughness
    paint = tree.nodes.new("ShaderNodeVertexColor")
    paint.layer_name = "Paint"

    def math_node(kind, a, b):
        node = tree.nodes.new("ShaderNodeVectorMath")
        node.operation = kind
        for socket, value in zip(node.inputs, (a, b)):
            if isinstance(value, tuple):
                socket.default_value = value
            else:
                tree.links.new(value, socket)
        return node.outputs[0]

    gamma = tree.nodes.new("ShaderNodeGamma")
    gamma.inputs[1].default_value = 1 / 2.2
    tree.links.new(paint.outputs["Color"], gamma.inputs[0])
    shade = math_node("MULTIPLY", gamma.outputs[0], (1.35, 1.35, 1.35))
    color = picture(tree, texture, True).outputs["Color"]
    worn = tree.nodes.new("ShaderNodeMix")
    worn.data_type = "RGBA"
    sockets = [s for s in worn.inputs if s.type == "RGBA"]
    share = tree.nodes.new("ShaderNodeMath")
    share.operation = "MULTIPLY"
    share.inputs[1].default_value = .6
    tree.links.new(paint.outputs["Alpha"], share.inputs[0])
    tree.links.new(share.outputs[0], worn.inputs[0])
    tree.links.new(color, sockets[0])
    sockets[1].default_value = linear("tan")
    result = next(s for s in worn.outputs if s.type == "RGBA")
    tree.links.new(math_node("MULTIPLY", result, shade), shader.inputs["Base Color"])
    bump = tree.nodes.new("ShaderNodeNormalMap")
    tree.links.new(picture(tree, texture + "_Normal", False).outputs["Color"], bump.inputs["Color"])
    tree.links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return made


def levels(name):
    if name == "Cabin":
        return [cabin.make(), cabin.make(False)]
    return [furniture.MODELS[name]()]


def finish(name, one, title):
    if name == "Cabin":
        return one.finish(title, material, cabin.wear, 1.7)
    return one.finish(title, material, None, .7, .42)


def render(folder, names):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    inside = {"Couch": ((-3.1, cabin.FLOOR, .6), 90), "TV": ((3.6, cabin.FLOOR, .6), -90), "YogurtMachine": ((.6, cabin.FLOOR, 2.7), 180)}
    for name in names:
        obj = finish(name, levels(name)[0], name)
        print(name, sum(len(p.vertices) - 2 for p in obj.data.polygons), "triangles")
        if len(names) > 1 and name in inside:
            place, turn = inside[name]
            obj.location = kit.to_blender(place)
            obj.rotation_euler.z = -math.radians(turn)
    if len(names) > 1 or names == ["Cabin"]:
        views = {"front": ((-5.5, 1.7, -14), (0, 3.0, 0), 28), "side": ((12, 3.2, -9), (1.2, 3.2, 0), 28), "back": ((-10.5, 6.5, 9), (0, 3, 0), 28),
                 "door": ((-1.6, 1.7, -8.6), (-.2, 2.3, -3), 24), "inside": ((1.6, 2.0, -3.0), (-.9, 1.3, 2.2), 20), "inside2": ((-1.5, 2.2, 2.6), (2.8, 1.3, -.3), 20)}
    else:
        views = {names[0]: ((-1.9, 2.0, 3.4), (0, .85, 0), 35), names[0] + "2": ((1.6, 1.5, 2.6), (.1, .9, 0), 35)}
    mesh = bpy.data.meshes.new("Soil")
    mesh.from_pydata([(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [], [(0, 1, 2, 3)])
    soil = bpy.data.objects.new("Soil", mesh)
    scene.collection.objects.link(soil)
    grass = bpy.data.materials.new("Soil")
    grass.use_nodes = True
    next(n for n in grass.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = linear("grass")
    mesh.materials.append(grass)
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.angle = 3.4, .05
    sun.rotation_euler = kit.to_blender((.62, -.62, .78)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(sun)
    world = scene.world = bpy.data.worlds.new("Sky")
    world.use_nodes = True
    back = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    back.inputs[0].default_value, back.inputs[1].default_value = linear("horizon"), .9
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 1280, 800
    scene.view_settings.view_transform = "Standard"
    try:
        scene.eevee.taa_render_samples = 16
    except AttributeError:
        pass
    for name, (place, at, lens) in views.items():
        camera.location = kit.to_blender(place)
        camera.rotation_euler = (kit.to_blender(at) - kit.to_blender(place)).to_track_quat("-Z", "Y").to_euler()
        camera.data.lens = lens
        scene.render.filepath = os.path.join(folder, "home-" + name + ".png")
        bpy.ops.render.render(write_still=True)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--render" in arguments:
        at = arguments.index("--render")
        folder = arguments[at + 1]
        names = arguments[:at] + arguments[at + 2:]
        render(folder, names or ["Cabin", *furniture.MODELS])
        return
    for name in [a for a in arguments if a != "--force"] or ["Cabin", *furniture.MODELS]:
        path = os.path.join(FOLDER, name + ".blend")
        if os.path.exists(path) and "--force" not in arguments:
            bpy.ops.wm.open_mainfile(filepath=path)
            if any("made" in o for o in bpy.data.objects):
                print("KEPT", path)
                continue
        start = time.time()
        bpy.ops.wm.read_factory_settings(use_empty=True)
        made = levels(name)
        count = []
        for number, one in enumerate(made):
            obj = finish(name, one, name if len(made) == 1 else f"{name}_LOD{number}")
            obj["made"] = "ArtSource/Cabin/build_home.py"
            obj.hide_set(number > 0)
            count.append(sum(len(p.vertices) - 2 for p in obj.data.polygons))
        bpy.ops.outliner.orphans_purge(do_recursive=True)
        # Git keeps the old versions.
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
        bpy.ops.file.make_paths_relative()
        bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
        print("MADE", name, count, round(time.time() - start), "s")


main()
