"""Materials, pictures and files for the models that kit.py makes. In Blender they look almost like with PaintedModel.shader."""
import json
import math
import os

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TEXTURES = os.path.join(HERE, "..", "..", "Assets", "Meshes", "Environment", "AutumnForest-new-meshes", "Textures")
with open(os.path.join(HERE, "..", "Forest", "palette.json"), encoding="utf-8") as file:
    PALETTE = json.load(file)
# The material, its texture, and how rough it is.
PAINTED = {"Autumn_Cabin": ("Cabin", .85), "Autumn_Furniture": ("Furniture", .6), "Autumn_Things": ("Things", .7), "Autumn_Moss": ("Grass", .9),
           "Autumn_Cutout": ("Cutout", .8), "Autumn_Van": ("Van", .5), "Autumn_Studio": ("Studio", .7),
           "Autumn_Wheelchair": ("Wheelchair", .6), "Autumn_Clothes": ("Clothes", .85)}
# The ones that shine: only a texture, without bumps or shade in the vertices.
SHINY = {"Autumn_Glasses": ("Glasses", .2)}
PLAIN = {"Autumn_Yogurt": ("yogurt", .35, 1), "Autumn_Berry": ("berry", .45, 1), "Autumn_Honey": ("honey", .15, 1), "Autumn_Glass": ("horizon", .1, .22)}


def linear(name):
    channels = [int(PALETTE[name][i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return (*[c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels], 1)


def picture(tree, name, is_color):
    node = tree.nodes.new("ShaderNodeTexImage")
    node.image = bpy.data.images.load(os.path.abspath(os.path.join(TEXTURES, "Autumn_" + name + ".png")), check_existing=True)
    if not is_color:
        node.image.colorspace_settings.is_data = True
    return node


def material(name):
    made = bpy.data.materials.get(name)
    if made:
        return made
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    # Like in Unity, so that nothing inside out goes unnoticed.
    made.use_backface_culling = True
    tree = made.node_tree
    shader = next(node for node in tree.nodes if node.type == "BSDF_PRINCIPLED")
    if name in PLAIN:
        color, rough, alpha = PLAIN[name]
        shader.inputs["Base Color"].default_value = linear(color)
        shader.inputs["Roughness"].default_value = rough
        shader.inputs["Alpha"].default_value = alpha
        return made
    if name in SHINY:
        texture, shader.inputs["Roughness"].default_value = SHINY[name]
        tree.links.new(picture(tree, texture, True).outputs["Color"], shader.inputs["Base Color"])
        return made
    texture, rough = PAINTED[name]
    shader.inputs["Roughness"].default_value = rough
    paint = tree.nodes.new("ShaderNodeVertexColor")
    paint.layer_name = "Paint"
    gamma = tree.nodes.new("ShaderNodeGamma")
    gamma.inputs[1].default_value = 1 / 2.2
    tree.links.new(paint.outputs["Color"], gamma.inputs[0])
    brighter, both = tree.nodes.new("ShaderNodeVectorMath"), tree.nodes.new("ShaderNodeVectorMath")
    brighter.operation = both.operation = "MULTIPLY"
    brighter.inputs[1].default_value = (1.35, 1.35, 1.35)
    tree.links.new(gamma.outputs[0], brighter.inputs[0])
    tree.links.new(picture(tree, texture, True).outputs["Color"], both.inputs[0])
    tree.links.new(brighter.outputs[0], both.inputs[1])
    tree.links.new(both.outputs[0], shader.inputs["Base Color"])
    bump = tree.nodes.new("ShaderNodeNormalMap")
    tree.links.new(picture(tree, texture + "_Normal", False).outputs["Color"], bump.inputs["Color"])
    tree.links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return made


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def save(path):
    """Git keeps the old versions."""
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)


def light(scene, strength=3.4, sky=.9):
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.angle = strength, .05
    sun.rotation_euler = Vector((-.62, .62, -.95)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(sun)
    world = scene.world = bpy.data.worlds.new("Sky")
    world.use_nodes = True
    back = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    back.inputs[0].default_value, back.inputs[1].default_value = linear("shade"), sky


def camera(scene, wide=800, high=640):
    made = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(made)
    scene.camera = made
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = wide, high
    scene.view_settings.view_transform = "Standard"
    try:
        scene.eevee.taa_render_samples = 16
    except AttributeError:
        pass
    return made


def shoot(path, place, at, lens=50):
    """Places are Blender's."""
    scene = bpy.context.scene
    scene.camera.location = place
    scene.camera.rotation_euler = (Vector(at) - Vector(place)).to_track_quat("-Z", "Y").to_euler()
    scene.camera.data.lens = lens
    scene.camera.data.clip_start = .01
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def render(folder, name, objects, turns=(35, 215), high=28):
    """From two sides, as near as the whole thing fits."""
    scene = bpy.context.scene
    light(scene)
    camera(scene)
    corners = [o.matrix_world @ Vector(c) for o in objects for c in o.bound_box]
    low, top = (Vector([f(c[i] for c in corners) for i in range(3)]) for f in (min, max))
    middle, far = (low + top) / 2, (top - low).length * 1.9
    for number, turn in enumerate(turns):
        a, b = math.radians(turn), math.radians(high)
        way = Vector((math.sin(a) * math.cos(b), -math.cos(a) * math.cos(b), math.sin(b)))
        shoot(os.path.join(folder, f"{name}-{number}.png"), middle + way * far, middle)
