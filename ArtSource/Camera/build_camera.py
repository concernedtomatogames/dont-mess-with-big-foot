"""Makes Polaroid.blend and Photo.blend, the camera and its prints.

The camera is Santiago's POLAROID.fbx, joined into a single mesh. Its shape, colors and size don't change. The print is
a card of the size of a real one, a little curled.

Run headless from the repository root. It won't overwrite a file without --replace:
  blender -b --factory-startup -P ArtSource/Camera/build_camera.py [-- --replace]
"""
import os
import sys

import bpy
import bmesh

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../.."))
FOLDER = os.path.join(ROOT, "Assets/Meshes/Interactables")
WIDTH, HEIGHT, THICK = 0.088, 0.107, 0.0008
CURL = 0.0035       # how far the top and the bottom bend forward
COLUMNS, ROWS = 4, 8
CORNER = 0.0022


def save(name):
    path = os.path.join(FOLDER, name + ".blend")
    if os.path.exists(path) and "--replace" not in sys.argv:
        sys.exit(path + " exists. Use --replace to lose the changes made to it by hand.")
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)


def camera():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(FOLDER, "POLAROID.fbx"))
    parts = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    whole = next(o for o in parts if o.name == "Camara")
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = whole
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.make_single_user(object=True, obdata=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    whole.name = whole.data.name = "Polaroid"
    whole.data.materials[whole.data.materials.find("Material")].name = "Rim"
    # The facets of the round parts show up close. The hard edges stay.
    bpy.ops.object.shade_auto_smooth(angle=0.7)
    for modifier in list(whole.modifiers):
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    save("Polaroid")


def photo():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh = bpy.data.meshes.new("Photo")
    shape = bmesh.new()
    uv = shape.loops.layers.uv.new("UVMap")

    def side(y_off):
        rows = []
        for r in range(ROWS + 1):
            v = r / ROWS
            row = []
            for c in range(COLUMNS + 1):
                u = c / COLUMNS
                inset = CORNER * 0.3 if r in (0, ROWS) and c in (0, COLUMNS) else 0
                x = (u - 0.5) * (WIDTH - 2 * inset)
                z = (v - 0.5) * (HEIGHT - 2 * inset)
                y = -CURL * (2 * v - 1) ** 2 + y_off
                row.append((shape.verts.new((x, y, z)), (u, v)))
            rows.append(row)
        return rows

    front, back = side(-THICK / 2), side(THICK / 2)

    def face(corners, material):
        f = shape.faces.new([v for v, _ in corners])
        f.material_index = material
        f.smooth = material == 0 or len({round(v.co.y - w.co.y, 5) for v, _ in corners for w, _ in corners}) > 0
        for loop, (_, at) in zip(f.loops, corners):
            loop[uv].uv = at

    for r in range(ROWS):
        for c in range(COLUMNS):
            face([front[r][c], front[r][c + 1], front[r + 1][c + 1], front[r + 1][c]], 0)
            face([back[r][c], back[r + 1][c], back[r + 1][c + 1], back[r][c + 1]], 1)
    edge = ([front[0][c] for c in range(COLUMNS + 1)], [back[0][c] for c in range(COLUMNS + 1)])
    top = ([back[ROWS][c] for c in range(COLUMNS + 1)], [front[ROWS][c] for c in range(COLUMNS + 1)])
    left = ([back[r][0] for r in range(ROWS + 1)], [front[r][0] for r in range(ROWS + 1)])
    right = ([front[r][COLUMNS] for r in range(ROWS + 1)], [back[r][COLUMNS] for r in range(ROWS + 1)])
    for a, b in (edge, top, left, right):
        for i in range(len(a) - 1):
            face([b[i], b[i + 1], a[i + 1], a[i]], 1)
    shape.normal_update()
    shape.to_mesh(mesh)
    for name, color in (("PhotoFront", (0.95, 0.92, 0.85, 1)), ("PhotoBack", (0.045, 0.04, 0.038, 1))):
        material = bpy.data.materials.new(name)
        material.use_nodes = True
        shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value = color
        shader.inputs["Roughness"].default_value = 0.45
        mesh.materials.append(material)
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("Photo", mesh))
    save("Photo")


camera()
photo()
