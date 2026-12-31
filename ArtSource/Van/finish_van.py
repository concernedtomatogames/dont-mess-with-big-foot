"""Turns Santiago's block-out in Assets/Meshes/Van.blend into the finished 1970s van, as one mesh.

It follows the reference photo linked in that file: copper paint, sun visor over the windshield, black hood with a
scoop, chrome grille and bumper, side pipes and flared wheel arches. It has no real brands.

It already ran. To run it again, first get the block-out back from git (commit d8cef5a), then from the repository root:
  blender -b Assets/Meshes/Van.blend -P ArtSource/Van/finish_van.py
and after it ArtSource/Props/fix_inside_out.py, because the wheels of one side come out inside out.
Coordinates are Unity's, see blendkit.py. The front of the van looks towards +z.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Props"))
from blendkit import Model  # noqa: E402

COPPER = ("VanCopper", (0.72, 0.31, 0.14), 0.5)
BLACK = ("VanBlack", (0.09, 0.08, 0.08))
CHROME = ("VanChrome", (0.80, 0.81, 0.82), 0.3)
GLASS = ("VanGlass", (0.16, 0.20, 0.23), 0.15)
CREAM = ("VanCream", (1.00, 0.95, 0.86))
YELLOW = ("VanYellow", (0.95, 0.70, 0.20))
AMBER = ("VanAmber", (0.98, 0.50, 0.08))
RED = ("VanRed", (0.70, 0.08, 0.06))

GROUND = 1.2  # The block-out is centered on its body. This is how far below that the wheels touch the ground.
WHEELS = (2.08, -1.48)
AXLE = 0.39


def block_out(model):
    """His mesh: mirrored, closed below, with the right material on each face, rounded, and with wheel arches."""
    source = bpy.data.objects.get("Cube")
    if source is None:
        raise SystemExit("There is no block-out in this file. Is the van already finished?")
    mesh = model.mesh
    mesh.from_mesh(source.data)
    mesh.transform(source.matrix_world)
    for layer in list(mesh.loops.layers.uv):
        mesh.loops.layers.uv.remove(layer)
    # Two faces on the mirror plane would end up inside the body.
    inside = [face for face in mesh.faces if all(abs(vertex.co.x) < 0.001 for vertex in face.verts)]
    bmesh.ops.delete(mesh, geom=inside, context="FACES_ONLY")
    bmesh.ops.mirror(
        mesh, geom=mesh.verts[:] + mesh.edges[:] + mesh.faces[:], matrix=Matrix.Identity(4), merge_dist=0.002, axis="X")
    bmesh.ops.remove_doubles(mesh, verts=mesh.verts, dist=0.002)
    bmesh.ops.holes_fill(mesh, edges=[edge for edge in mesh.edges if edge.is_boundary])
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    if mesh.calc_volume(signed=True) < 0:
        bmesh.ops.reverse_faces(mesh, faces=mesh.faces)
    mesh.normal_update()
    open_edges = sum(not edge.is_manifold for edge in mesh.edges)
    print("VAN body", round(mesh.calc_volume(signed=True), 2), "m3,", open_edges, "open edges")

    windows = []
    for face in mesh.faces:
        x, y, z = face.calc_center_median()
        front = -y
        material = COPPER
        if 0.33 < z < 0.79 and abs(x) > 1.0 and 1.8 < front < 2.63:
            material = GLASS
            windows.append(face)
        elif 0.33 < z < 0.79 and front > 2.55 and face.normal.y < -0.8:
            material = GLASS
        elif -0.75 < z < -0.49 and front > 2.96:
            material = CHROME
        elif -0.46 < z < -0.15 and front > 2.93 and face.normal.y < -0.9:
            material = BLACK
        face.material_index = model._material(material)
    bmesh.ops.inset_region(mesh, faces=windows, thickness=0.025, depth=-0.02)

    def on_side(vertex):
        return abs(abs(vertex.co.x) - 1.006) < 0.004

    def on_roof(vertex):
        return vertex.co.z > 0.985

    def on_back(vertex):
        return vertex.co.y > 2.49

    corners = [edge for edge in mesh.edges if (
        all(on_side(v) and on_roof(v) for v in edge.verts)
        or all(on_side(v) and on_back(v) for v in edge.verts)
        or all(on_roof(v) and on_back(v) for v in edge.verts))]
    bmesh.ops.bevel(mesh, geom=corners, offset=0.13, segments=3, profile=0.5, affect="EDGES", clamp_overlap=True)
    for vertex in mesh.verts:
        height = vertex.co.z
        if height > 0.3:
            # The sides lean in towards the roof, and the roof bulges up.
            vertex.co.x *= 1 - 0.075 * (height - 0.3) / 0.69
        if height > 0.985:
            vertex.co.z += 0.07 * (1 - abs(vertex.co.x)) ** 0.5 if abs(vertex.co.x) < 1 else 0
    mesh.transform(Matrix.Translation((0, 0, GROUND)))
    cut_arches(model)


def cut_arches(model):
    body = bpy.data.meshes.new("Body")
    model.mesh.to_mesh(body)
    for name in model.materials:
        body.materials.append(bpy.data.materials[name])
    holder = bpy.data.objects.new("Body", body)
    bpy.context.scene.collection.objects.link(holder)
    cutters = []
    for forward in WHEELS:
        for side in (-1, 1):
            shape = bmesh.new()
            bmesh.ops.create_cone(shape, cap_ends=True, segments=24, radius1=0.49, radius2=0.49, depth=0.7)
            cutter = bpy.data.objects.new("Cutter", bpy.data.meshes.new("Cutter"))
            shape.to_mesh(cutter.data)
            shape.free()
            cutter.matrix_world = Matrix.Translation((side * 0.95, -forward, AXLE)) @ Matrix.Rotation(math.pi / 2, 4, "Y")
            bpy.context.scene.collection.objects.link(cutter)
            cutter.data.materials.append(bpy.data.materials["VanBlack"])
            cut = holder.modifiers.new("Arch", "BOOLEAN")
            cut.operation, cut.solver, cut.object = "DIFFERENCE", "EXACT", cutter
            cut.material_mode = "TRANSFER"
            cutters.append(cutter)
    bpy.context.view_layer.update()
    evaluated = holder.evaluated_get(bpy.context.evaluated_depsgraph_get())
    result = bpy.data.meshes.new_from_object(evaluated)
    model.materials = [material.name for material in result.materials]
    model.mesh.clear()
    model.mesh.from_mesh(result)
    for extra in [holder, *cutters]:
        bpy.data.objects.remove(extra)


def front(model):
    for side in (-1, 1):
        model.box((side * 0.80, 0.895, 2.945), (0.32, 0.30, 0.07), CHROME)
        model.cone((side * 0.80, 0.895, 2.97), (side * 0.80, 0.895, 3.02), 0.115, 0.095, CREAM, sides=14)
        model.box((side * 0.52, 0.93, 2.955), (0.20, 0.075, 0.05), AMBER)
        model.box((side * 1.0, 0.86, 2.62), (0.03, 0.06, 0.16), AMBER)
        model.tube([(side * 0.12 - 0.1, 1.55, 2.69), (side * 0.12 + 0.36, 1.68, 2.665)], 0.012, BLACK, sides=4)
    for row in range(6):
        model.box((0, 0.765 + row * 0.052, 2.95), (1.28, 0.016, 0.04), CHROME)
    model.box((0, 0.58, 3.07), (0.34, 0.15, 0.02), CREAM)

    # The hood slopes 55 degrees, so its panel and scoop do too.
    def on_hood(along, away, size, material):
        up, forward = math.cos(math.radians(55)), math.sin(math.radians(55))
        center = (0, 1.294 - along * forward + away * up, 2.818 + along * up + away * forward)
        model.box(center, size, material, pitch=55)

    on_hood(0.0, 0.0, (1.36, 0.03, 0.46), BLACK)
    on_hood(-0.02, 0.05, (0.52, 0.11, 0.30), BLACK)
    on_hood(0.12, 0.055, (0.42, 0.07, 0.04), CHROME)


def sides(model):
    for side in (-1, 1):
        x = side * 1.012
        outward = (side, 0, 0)
        for forward in (1.76, 2.66):
            model.panel([(x, 0.95, forward), (x, 1.5, forward), (x, 1.5, forward - 0.015), (x, 0.95, forward - 0.015)], BLACK, outward)
        model.box((side * 1.02, 1.38, 1.88), (0.03, 0.035, 0.14), CHROME)
        # Mirror on two arms.
        for low in (1.36, 1.5):
            model.tube([(side * 1.0, low, 2.22), (side * 1.19, 1.58, 2.24)], 0.014, CHROME, sides=5)
        model.box((side * 1.2, 1.68, 2.24), (0.17, 0.27, 0.06), CHROME)
        # Stripes that sweep up towards the back.
        sweep = [(1.62, 0.0), (0.3, 0.0), (-0.6, 0.06), (-1.3, 0.2), (-1.9, 0.33), (-2.34, 0.38)]
        for base, color in ((1.27, YELLOW), (1.17, CREAM), (1.07, YELLOW)):
            for (z1, up1), (z2, up2) in zip(sweep, sweep[1:]):
                def at(y, z):
                    # Follows the side where it leans in.
                    return (side * (1.012 - max(y - 1.5, 0) * 0.075 / 0.69), y, z)

                model.panel([at(base + up1, z1), at(base + up1 - 0.07, z1), at(base + up2 - 0.07, z2), at(base + up2, z2)], color, outward)
        # A porthole near the back.
        for radius, depth, color in ((1.0, 0.012, CHROME), (0.8, 0.02, GLASS)):
            ring = [(side * (0.985 + depth - (math.sin(a) * 0.19 * radius) * 0.105), 1.86 + math.sin(a) * 0.19 * radius,
                     -1.72 + math.cos(a) * 0.12 * radius - math.sin(a) * 0.03) for a in (math.tau * i / 14 for i in range(14))]
            model.panel(ring, color, outward)
        model.tube([(side * 1.05, 0.27, 1.45), (side * 1.05, 0.27, -0.78), (side * 1.12, 0.27, -0.92)], 0.06, CHROME, sides=8)
        for forward in WHEELS:
            arc = [math.radians(a) for a in range(-8, 189, 14)]
            model.tube([(side * 1.0, AXLE + math.sin(a) * 0.51, forward + math.cos(a) * 0.51) for a in arc], 0.05, COPPER, sides=6)
            wheel(model, side, forward)


def wheel(model, side, forward):
    def disc(inner, outer, radius, material, sides=20, taper=1.0):
        model.cone((side * inner, AXLE, forward), (side * outer, AXLE, forward), radius, radius * taper, material, sides)

    disc(0.74, 1.0, AXLE, BLACK)
    disc(0.98, 1.012, 0.27, CHROME)
    disc(1.0, 1.018, 0.225, BLACK)
    for spoke in range(5):
        a = math.tau * spoke / 5 + 0.3
        model.cone((side * 1.02, AXLE, forward), (side * 1.02, AXLE + math.sin(a) * 0.23, forward + math.cos(a) * 0.23), 0.035, 0.045, CHROME, sides=4)
    disc(1.0, 1.05, 0.065, CHROME, sides=10, taper=0.7)


def back(model):
    z = -2.505
    model.panel([(-0.008, 0.45, z), (-0.008, 2.0, z), (0.008, 2.0, z), (0.008, 0.45, z)], BLACK, (0, 0, -1))
    for side in (-1, 1):
        def x(value):
            return side * value

        model.panel([(x(0.12), 1.48, z), (x(0.12), 1.93, z), (x(0.68), 1.93, z), (x(0.72), 1.48, z)], GLASS, (0, 0, -1))
        model.box((x(0.86), 1.08, -2.5), (0.13, 0.30, 0.05), RED)
        model.box((x(0.86), 0.87, -2.5), (0.13, 0.09, 0.05), AMBER)
    model.box((0.1, 1.25, -2.52), (0.04, 0.16, 0.04), CHROME)
    model.box((0, 0.52, -2.56), (2.02, 0.17, 0.12), CHROME)
    model.box((-0.4, 0.85, -2.51), (0.34, 0.16, 0.02), CREAM)


def main():
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    model = Model("Van", fresh_file=False)
    block_out(model)
    front(model)
    sides(model)
    back(model)
    bpy.data.objects.remove(bpy.data.objects["Cube"])
    van = model.make_object()
    # The photo stays in the file for whoever edits it next, moved up like the van.
    bpy.data.objects["Empty"].name = "Reference"
    bpy.data.objects["Reference"].location.z += GROUND
    for data in (bpy.data.meshes, bpy.data.materials):
        for unused in [one for one in data if one.users == 0]:
            data.remove(unused)
    print("VAN", sum(len(f.vertices) - 2 for f in van.data.polygons), "triangles", [round(v, 2) for v in van.dimensions])
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else bpy.data.filepath
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=out, compress=True, relative_remap=True)


main()
