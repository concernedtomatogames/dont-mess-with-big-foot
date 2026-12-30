"""Puts together low-poly models as one Blender object with one mesh. Every shape added is a loose island of it.

Coordinates are Unity's: x is right, y is up, z is forward, in meters. The kit turns them into Blender's, so the model
looks towards -Y there and towards +Z in Unity.
"""
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector, noise


def to_blender(point):
    x, y, z = point
    return Vector((-x, -z, y))


def linear(channel):
    return channel / 12.92 if channel <= 0.04045 else ((channel + 0.055) / 1.055) ** 2.4


class Model:
    def __init__(self, name, fresh_file=True):
        if fresh_file:
            bpy.ops.wm.read_factory_settings(use_empty=True)
        self.name = name
        self.mesh = bmesh.new()
        self.materials = []
        self.bones = []
        # Which bone each vertex follows: 0 is none, 1 is the first bone.
        self.follows = self.mesh.verts.layers.int.new("bone")

    # ------------------------------------------------------------ shapes

    def _finish(self, vertices, material, bone, outward=True):
        faces = list({face for vertex in vertices for face in vertex.link_faces})
        for face in faces:
            face.material_index = self._material(material)
        if outward:
            bmesh.ops.recalc_face_normals(self.mesh, faces=faces)
        if bone:
            number = 1 + [one[0] for one in self.bones].index(bone)
            for vertex in vertices:
                vertex[self.follows] = number
        return self

    def _material(self, material):
        """A material is a name, a color and, if it shines, a roughness."""
        name, color, *roughness = material
        if name not in self.materials:
            made = bpy.data.materials.new(name)
            made.use_nodes = True
            shader = next(node for node in made.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
            shader.inputs["Base Color"].default_value = (*[linear(c) for c in color], 1)
            shader.inputs["Roughness"].default_value = roughness[0] if roughness else 0.9
            made.diffuse_color = (*[linear(c) for c in color], 1)
            self.materials.append(name)
        return self.materials.index(name)

    def box(self, center, size, material, tilt=0.0, pitch=0.0, bone=None):
        """tilt turns it around its z axis and pitch around its x axis, in degrees."""
        corners = bmesh.ops.create_cube(self.mesh, size=1)["verts"]
        turn = Matrix.Rotation(math.radians(pitch), 3, "X") @ Matrix.Rotation(math.radians(tilt), 3, "Z")
        for corner in corners:
            local = turn @ Vector(a * b for a, b in zip(corner.co, size))
            corner.co = to_blender(local + Vector(center))
        return self._finish(corners, material, bone)

    def cone(self, bottom, top, bottom_radius, top_radius, material, sides=8, bone=None):
        """From one point to another, so it also makes logs, legs and wheels."""
        bottom, top = Vector(bottom), Vector(top)
        axis = top - bottom
        corners = bmesh.ops.create_cone(
            self.mesh, cap_ends=True, segments=sides, radius1=bottom_radius, radius2=max(top_radius, 0.001), depth=axis.length)["verts"]
        turn = Vector((0, 0, 1)).rotation_difference(axis).to_matrix()
        for corner in corners:
            corner.co = to_blender(turn @ corner.co + (bottom + top) / 2)
        return self._finish(corners, material, bone)

    def blob(self, center, size, material, roughness=0.0, seed=0, detail=1, bone=None):
        """A ball. With roughness it becomes a lump."""
        corners = bmesh.ops.create_icosphere(self.mesh, subdivisions=detail + 1, radius=1)["verts"]
        for corner in corners:
            bump = 1 + noise.noise(corner.co * 1.3 + Vector((seed * 7.3, seed * 1.9, 0))) * roughness
            corner.co = to_blender(Vector(a * b * bump for a, b in zip(corner.co, size)) + Vector(center))
        return self._finish(corners, material, bone)

    def tube(self, points, radius, material, sides=6, bone=None):
        for start, end in zip(points, points[1:]):
            self.cone(start, end, radius, radius, material, sides, bone)
        return self

    def panel(self, corners, material, facing):
        """One flat face that looks in the direction of facing."""
        face = self.mesh.faces.new([self.mesh.verts.new(to_blender(corner)) for corner in corners])
        face.normal_update()
        if face.normal.dot(to_blender(facing)) < 0:
            face.normal_flip()
        face.material_index = self._material(material)
        return self

    def surface(self, height, x_range, z_range, cell, material_at):
        """Ground seen from above: height and material_at are functions of x and z."""
        columns = math.ceil((x_range[1] - x_range[0]) / cell)
        rows = math.ceil((z_range[1] - z_range[0]) / cell)
        grid = []
        for row in range(rows + 1):
            for column in range(columns + 1):
                x, z = x_range[0] + column * cell, z_range[0] + row * cell
                grid.append(self.mesh.verts.new(to_blender((x, height(x, z), z))))
        for row in range(rows):
            for column in range(columns):
                a = row * (columns + 1) + column
                face = self.mesh.faces.new([grid[i] for i in (a, a + 1, a + columns + 2, a + columns + 1)])
                face.normal_update()
                if face.normal.z < 0:
                    face.normal_flip()
                face.smooth = True
                face.material_index = self._material(
                    material_at(x_range[0] + (column + 0.5) * cell, z_range[0] + (row + 0.5) * cell))
        return self

    # ------------------------------------------------------------ skeleton

    def bone(self, name, start, end, parent=None):
        """Shapes made with bone=name follow it."""
        self.bones.append((name, to_blender(start), to_blender(end), parent))
        return self

    # ------------------------------------------------------------ file

    def save(self, path):
        model = self.make_object()
        os.makedirs(os.path.dirname(path), exist_ok=True)
        # Git keeps the old versions, so Blender's .blend1 copies would only be clutter.
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
        triangles = sum(len(face.vertices) - 2 for face in model.data.polygons)
        print(f"SAVED {path}: {triangles} triangles, {len(self.materials)} materials")

    def make_object(self):
        self.mesh.verts.index_update()
        weights = {}
        layer = self.mesh.verts.layers.int.get("bone")
        if self.bones:
            for vertex in self.mesh.verts:
                if vertex[layer]:
                    weights.setdefault(self.bones[vertex[layer] - 1][0], []).append(vertex.index)
        if layer:
            self.mesh.verts.layers.int.remove(layer)
        data = bpy.data.meshes.new(self.name)
        self.mesh.to_mesh(data)
        self.mesh.free()
        for name in self.materials:
            data.materials.append(bpy.data.materials[name])
        model = bpy.data.objects.new(self.name, data)
        bpy.context.scene.collection.objects.link(model)
        if self.bones:
            self._add_skeleton(model, weights)
        return model

    def _add_skeleton(self, model, weights):
        armature = bpy.data.armatures.new(self.name + "Skeleton")
        skeleton = bpy.data.objects.new(self.name + "Skeleton", armature)
        bpy.context.scene.collection.objects.link(skeleton)
        bpy.context.view_layer.objects.active = skeleton
        bpy.ops.object.mode_set(mode="EDIT")
        for name, start, end, parent in self.bones:
            bone = armature.edit_bones.new(name)
            bone.head, bone.tail = start, end
            if parent:
                bone.parent = armature.edit_bones[parent]
        bpy.ops.object.mode_set(mode="OBJECT")
        for bone, vertices in weights.items():
            model.vertex_groups.new(name=bone).add(vertices, 1.0, "REPLACE")
        model.parent = skeleton
        model.modifiers.new("Skeleton", "ARMATURE").object = skeleton
