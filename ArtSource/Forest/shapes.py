"""The shapes of the forest: balls and rocks with flat plates and soft edges, trunks with roots, branches, leaves and grass.

Coordinates are Blender's, in meters: z is up. Every shape brings its own normals, so plates look flat and their edges
round without needing many triangles.
"""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree


def smooth(start, end, x):
    t = min(max((x - start) / (end - start), 0), 1)
    return t * t * (3 - 2 * t)


def around(index, count, seed):
    """Directions spread evenly over a ball, then pushed around a little so nothing looks regular."""
    z = 1 - 2 * (index + 0.5) / count
    angle = index * 2.39996 + seed * 1.7
    flat = math.sqrt(1 - z * z)
    push = noise.noise_vector(Vector((index * 3.17, seed * 5.31, 0.7))) * (1.5 / math.sqrt(count))
    return (Vector((flat * math.cos(angle), flat * math.sin(angle), z)) + push).normalized()


class Part:
    """Collects vertices with their normals, and turns them into one mesh."""

    def __init__(self):
        self.points, self.normals, self.faces, self.uvs, self.materials = [], [], [], [], []

    def vertex(self, point, normal):
        self.points.append(Vector(point))
        self.normals.append(Vector(normal).normalized())
        return len(self.points) - 1

    def face(self, corners, uvs, material):
        # From all the corners: three of them may be almost in a line.
        flat = sum((self.points[a].cross(self.points[b]) for a, b in zip(corners, corners[1:] + corners[:1])), Vector())
        # Unity doesn't draw the back of a face, so each one must look the same way as its normals.
        if flat.dot(sum((self.normals[i] for i in corners), Vector())) < 0:
            corners, uvs = corners[::-1], uvs[::-1]
        if len(corners) == 4:
            # A bent one can fold over itself when it is split along the wrong diagonal.
            ways = [((0, 1, 2), (0, 2, 3)), ((1, 2, 3), (1, 3, 0))]
            worst = [min(self.facing([corners[i] for i in half]) for half in way) for way in ways]
            if min(worst) < 0.15:
                for half in ways[worst.index(max(worst))]:
                    self.add_face([corners[i] for i in half], [uvs[i] for i in half], material)
                return
        self.add_face(corners, uvs, material)

    def facing(self, corners):
        """1 if a triangle looks the same way as its normals, -1 if it looks the other way."""
        a, b, c = (self.points[i] for i in corners)
        flat = (b - a).cross(c - a)
        if flat.length < 1e-6:
            return 1
        return flat.normalized().dot(sum((self.normals[i] for i in corners), Vector()).normalized())

    def add_face(self, corners, uvs, material):
        self.faces.append(tuple(corners))
        self.uvs.append(uvs)
        self.materials.append(material)

    def triangles(self):
        return sum(len(f) - 2 for f in self.faces)

    def build(self, name, materials):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.points, [], self.faces)
        layer = mesh.uv_layers.new(name="UVMap")
        layer.data.foreach_set("uv", [c for face in self.uvs for uv in face for c in uv])
        names = sorted(set(self.materials))
        for one in names:
            mesh.materials.append(materials(one))
        mesh.polygons.foreach_set("material_index", [names.index(one) for one in self.materials])
        mesh.polygons.foreach_set("use_smooth", [True] * len(self.faces))
        mesh.normals_split_custom_set_from_vertices(self.normals)
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


# ---------------------------------------------------------------- balls and rocks

class Ball:
    def __init__(self, center, size, plates=50, seed=0, uneven=0.05):
        self.center = Vector(center)
        self.size = Vector(size) if hasattr(size, "__len__") else Vector((size, size, size))
        self.plates, self.seed, self.uneven = plates, seed, uneven

    def share(self, point):
        """0 in the middle and about 1 on the surface."""
        return Vector([(p - c) / s for p, c, s in zip(point, self.center, self.size)]).length

    def cut(self, plates):
        """A block cut flat from every side."""
        mesh = bmesh.new()
        bmesh.ops.create_cube(mesh, size=4)
        for i in range(plates):
            out = around(i, plates, self.seed)
            reach = 0.965 + self.uneven * noise.noise(Vector((i * 2.3, self.seed * 1.1, 4.4))) * 1.6
            bmesh.ops.bisect_plane(mesh, geom=mesh.verts[:] + mesh.edges[:] + mesh.faces[:], plane_co=out * reach, plane_no=out,
                                   clear_outer=True)
            open_edges = [e for e in mesh.edges if e.is_boundary]
            if open_edges:
                bmesh.ops.contextual_create(mesh, geom=open_edges)
        bmesh.ops.remove_doubles(mesh, verts=mesh.verts[:], dist=0.07)
        bmesh.ops.dissolve_degenerate(mesh, edges=mesh.edges[:], dist=0.02)
        for vertex in mesh.verts:
            vertex.co = Vector([a * b for a, b in zip(vertex.co, self.size)]) + self.center
        # The new faces may look inwards, and then going around a corner of the block would skip some.
        bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces[:])
        mesh.normal_update()
        return mesh


def add_balls(part, balls, material, shade, plates=1.0, edge=0.055, soft=0.22, hide=()):
    """edge is how wide the round edge between two plates is, in meters. 0 leaves them out, for far away."""
    for number, ball in enumerate(balls):
        mesh = ball.cut(max(int(ball.plates * plates), 12))
        tops = {}
        for face in mesh.faces:
            if any(all(other.share(v.co) < 0.93 for v in face.verts) for other in [*balls, *hide] if other is not ball):
                continue
            tops[face] = noise.noise(Vector((face.index * 1.37, ball.seed * 2.1, 9.1)))
        kept = list(tops)
        for face in [f for f in mesh.faces if f not in tops]:
            mesh.faces.remove(face)
        # Each plate keeps its corners, moved in from the edges. The strips between two plates are the round edges.
        corners = {}
        for face in kept:
            middle = face.calc_center_median()
            for loop in face.loops:
                point = loop.vert.co
                if edge:
                    before, after = loop.link_loop_prev.vert.co - point, loop.link_loop_next.vert.co - point
                    shortest = min(before.length, after.length)
                    before, after = before.normalized(), after.normalized()
                    if after.cross(before).dot(face.normal) > 0:
                        wide = max(math.sqrt(max(1 - before.dot(after) ** 2, 0)), 0.35)
                        # Less than half of the edge, or the two corners of a short one would cross.
                        most = 0.42 * shortest / max(1 + before.dot(after), 1e-4)
                        move = (before + after) * min(edge / wide, most)
                    else:
                        move = (middle - point).normalized() * min(edge, 0.42 * shortest)
                    if move.length > (middle - point).length * 0.6:
                        move = (middle - point) * 0.6
                    point = point + move
                rounded = (loop.vert.co - ball.center).normalized()
                normal = face.normal.lerp(rounded, soft)
                corners[face, loop.vert] = part.vertex(point, normal)

        def uv(index, tone):
            point, normal = part.points[index], part.normals[index]
            return 0.5, min(max(shade(point, normal, number) + 0.045 * tone, 0.02), 0.98)

        for face in kept:
            ring = [corners[face, v] for v in face.verts]
            part.face(ring, [uv(i, tops[face]) for i in ring], material)
        if not edge:
            continue
        for line in mesh.edges:
            if len(line.link_faces) == 2:
                (a, b), (f, g) = line.verts, line.link_faces
                ring = [corners[f, a], corners[f, b], corners[g, b], corners[g, a]]
                part.face(ring, [uv(i, 0.6) for i in ring], material)
        for vertex in mesh.verts:
            faces = [f for f in vertex.link_faces]
            if len(faces) > 2 and not any(e.is_boundary for e in vertex.link_edges):
                ring = [loop.face for loop in sorted_loops(vertex)]
                ring = [corners[f, vertex] for f in ring]
                part.face(ring, [uv(i, 0.6) for i in ring], material)
        mesh.free()


def sorted_loops(vertex):
    """The corners around a vertex, in order."""
    first = vertex.link_loops[0]
    loops, current = [first], first
    for _ in range(len(vertex.link_loops) - 1):
        current = current.link_loop_prev.link_loop_radial_next
        loops.append(current)
    return loops


# ---------------------------------------------------------------- leaves

def add_leaf(part, surface, stem, way, side, length, width, material, tone, rows=5):
    """A thick leaf that lies on the surface and lifts its tip. surface(point) gives the nearest point and its normal."""
    profile = [(-1, 0.0), (-0.55, 0.75), (0, 0.45), (0.55, 0.75), (1, 0.0), (0, -0.5)] if rows > 3 else [(-1, 0), (0, 0.8), (1, 0), (0, -0.4)]
    thick = length * 0.13
    start = surface(stem)[1]
    rings = []
    for row in range(rows + 1):
        t = row / rows
        half = max(width * 1.98 * (t ** 0.55) * ((1 - t) ** 0.75), 0.002)
        spot, out = surface(stem + way * (t * length))
        # It is stiff, so it doesn't follow every crease below it.
        out = start.lerp(out, 0.55).normalized()
        lift = thick * (0.25 + 0.4 * math.sin(math.pi * min(t + 0.1, 1))) + length * 0.24 * t * t
        spot = spot + out * lift
        ring = []
        for across, high in profile:
            normal = out * (0.25 + high) + side * across * 0.8 + way * (0.5 * (t - 0.4))
            tall = thick * high * math.sin(math.pi * min(max(t * 0.9 + 0.07, 0), 1))
            ring.append(part.vertex(spot + side * (across * half) + out * tall, normal))
        rings.append(ring)
    count = len(profile)
    for a, b in zip(rings, rings[1:]):
        for i in range(count):
            j = (i + 1) % count
            shades = [(0.5, tone if k < count - 1 else tone - 0.3) for k in (i, j, j, i)]
            part.face([a[i], a[j], b[j], b[i]], shades, material)


def nearest_on(part, first_face):
    """Finds the nearest point of what was added since that face, and the way out of a small area around it."""
    tree = BVHTree.FromPolygons(part.points, part.faces[first_face:])

    def find(point, reach=0.3):
        spot, normal, _, _ = tree.find_nearest(point)
        out = Vector()
        for _, one, _, distance in tree.find_nearest_range(spot, reach):
            out += one * (reach - distance + 0.01)
        return spot, (out.normalized() if out.length > 0 else normal)
    return find


def leaf_spots(balls, seed, groups, middle, low=-0.45, high=0.5):
    """Places on the outer side of each ball, away from each other and from the other balls."""
    spots = []
    for number, ball in enumerate(balls):
        outwards = Vector((ball.center.x - middle.x, ball.center.y - middle.y, 0))
        options = []
        for i in range(90):
            out = around(i, 90, seed + number * 7)
            if not low < out.z < high:
                continue
            point = ball.center + Vector([a * b for a, b in zip(out, ball.size)])
            if any(other.share(point) < 1.3 for other in balls if other is not ball):
                continue
            options.append((out.dot(outwards) * 0.35 + 0.3 * noise.noise(Vector((i, seed, number))), point))
        options.sort(key=lambda one: -one[0])
        chosen = []
        for _ in range(groups):
            free = [p for _, p in options if all((p - c).length > max(ball.size) * 1.05 for c in chosen)]
            if free:
                chosen.append(free[0])
        spots += chosen
    return spots


def add_leaf_groups(part, spots, find, length, material, rows=5):
    """Three leaves that hang from one point."""
    for number, spot in enumerate(spots):
        stem, out = find(spot)
        down = Vector((0, 0, -1))
        down = (down - out * down.dot(out)).normalized()
        lean = 16 * noise.noise(Vector((number * 3.3, 1.2, 8.8)))
        for turn, size in ((-58, 0.86), (0, 1.0), (58, 0.86)):
            way = Matrix.Rotation(math.radians(turn + lean), 3, out) @ down
            side = out.cross(way).normalized()
            add_leaf(part, find, stem + way * length * 0.06, way, side, length * size, length * 0.27 * size, material,
                     0.93 + 0.05 * (turn == 0), rows)


# ---------------------------------------------------------------- wood

def add_tube(part, rings, uvs, normals_at, material, close=False):
    """Skin over rings of points, each with one point more than corners so the texture can end where it starts."""
    made = [[part.vertex(p, n) for p, n in zip(ring, normals_at[i])] for i, ring in enumerate(rings)]
    for i, (a, b) in enumerate(zip(made, made[1:])):
        for j in range(len(a) - 1):
            part.face([a[j], a[j + 1], b[j + 1], b[j]], [uvs[i][j], uvs[i][j + 1], uvs[i + 1][j + 1], uvs[i + 1][j]], material)
    if close:
        top = made[-1][:-1]
        part.face(top, [uvs[-1][j] for j in range(len(top))], material)
    return made


def smooth_normals(rings):
    points = np.array([[tuple(p) for p in ring] for ring in rings])
    along = np.gradient(points, axis=0)
    wrapped = np.concatenate([points[:, -2:-1], points, points[:, 1:2]], 1)
    across = wrapped[:, 2:] - wrapped[:, :-2]
    normals = np.cross(across, along)
    middle = points[:, :-1].mean(1, keepdims=True)
    # Rings that shrink to a point have no width to measure.
    flip = np.sign((normals * (points - middle)).sum(-1).mean()) or 1
    length = np.linalg.norm(normals, axis=-1, keepdims=True)
    return normals * flip / np.maximum(length, 1e-9)


class Trunk:
    """radius is the one at half height. A root is its direction in degrees, how far it reaches, and how much it bends."""

    def __init__(self, height, radius, roots, bend=(0, 0), top=0.72, seed=0, root_height=0.85, knot=0.0):
        self.height, self.radius, self.roots, self.bend = height, radius, roots, Vector(bend)
        self.top, self.seed, self.root_height, self.knot = top, seed, root_height, knot

    def middle(self, z):
        share = max(z / self.height, 0)
        sway = 0.09 * math.sin(share * 5 + self.seed) * self.radius * 4 * min(share * 3, 1)
        return Vector((self.bend.x * share ** 1.7 + sway, self.bend.y * share ** 1.7, z))

    def thickness(self, z):
        share = min(max(z / self.height, 0), 1)
        return self.radius * (1.12 + (self.top - 1.12) * share + 0.30 * math.exp(-max(z, 0) / 0.45))

    def point(self, angle, z):
        base = self.thickness(z)
        # Not a cylinder: a few wide flat sides, and long grooves that run up from between the roots.
        lump = noise.noise(Vector((math.cos(angle) * 1.5, math.sin(angle) * 1.5, z * 0.55 + self.seed * 3.7)))
        ridge = noise.noise(Vector((math.cos(angle) * 4.2, math.sin(angle) * 4.2, z * 0.35 + self.seed * 9.1)))
        radius = base * (1 + 0.17 * lump + 0.11 * ridge)
        turn = 0.0
        reach_up = max(z, 0) / self.root_height
        for way, reach, twist in self.roots:
            offset = (angle - math.radians(way) + math.pi) % (2 * math.pi) - math.pi
            tall = max(1 - reach_up, 0) ** 2.6
            # Narrower the further it goes, or the roots would melt into a cone.
            lobe = math.exp(-(offset / (0.34 - 0.18 * tall)) ** 2)
            radius += lobe * reach * tall
            # The groove above the root keeps its shape for a while.
            radius += lobe * base * 0.16 * math.exp(-max(z, 0) / 1.3)
            turn += lobe * math.radians(twist) * tall
        out = Vector((math.cos(angle + turn), math.sin(angle + turn), 0))
        return self.middle(z) + out * radius

    def angles(self, sides):
        """More of them where the roots are."""
        many = np.linspace(0, 2 * math.pi, 721)
        weight = np.ones(721)
        for way, _, _ in self.roots:
            offset = (many - math.radians(way) + math.pi) % (2 * math.pi) - math.pi
            weight += 2.6 * np.exp(-(offset / 0.26) ** 2)
        total = np.concatenate([[0], np.cumsum((weight[1:] + weight[:-1]) / 2)])
        return [float(a) for a in np.interp(np.linspace(0, total[-1], sides + 1), total, many)]

    def add(self, part, sides, levels, material, close=False):
        angles = self.angles(sides)
        rings, uvs, length = [], [], 0.0
        for i, z in enumerate(levels):
            ring = [self.point(a, z) for a in angles]
            if i:
                length += sum((p - q).length for p, q in zip(ring, rings[-1])) / len(ring)
            rings.append(ring)
            # The knot of the texture comes at another side on each tree.
            uvs.append([(a / (2 * math.pi) + self.knot, length / 4.6) for a in angles])
        if close:
            # A round end, for the trunks that split in two.
            middle = self.middle(levels[-1])
            for size, up in ((0.8, 0.10), (0.35, 0.17)):
                rings.append([middle + (p - middle) * size + Vector((0, 0, up)) for p in rings[len(levels) - 1]])
                uvs.append([(u, v + up / 4.6) for u, v in uvs[len(levels) - 1]])
        return add_tube(part, rings, uvs, smooth_normals(rings), material, close)


def add_stump(part, trunk, sides, levels):
    """A trunk that was cut at its last level, with its rings on top."""
    trunk.add(part, sides, levels, "Autumn_Bark")
    ring = [trunk.point(2 * math.pi * i / sides, levels[-1]) for i in range(sides)]
    middle = sum(ring, Vector()) / sides
    # The cut is a little lower than the bark around it.
    inner = [middle + (p - middle) * 0.97 - Vector((0, 0, 0.015)) for p in ring]
    corners = [part.vertex(p, (0, 0, 1)) for p in inner]
    uvs = [(0.5 + 0.485 * math.cos(2 * math.pi * i / sides), 0.5 + 0.485 * math.sin(2 * math.pi * i / sides)) for i in range(sides)]
    part.face(corners, uvs, "Autumn_StumpRings")
    rim = [part.vertex(p, (0, 0, 1)) for p in ring]
    for i in range(sides):
        j = (i + 1) % sides
        part.face([rim[i], rim[j], corners[j], corners[i]], [(i / sides, .1), (j / sides, .1), (j / sides, .11), (i / sides, .11)], "Autumn_Bark")


def add_branch(part, points, start, end, material, sides=10, rows=8, trunk=None, flare=0.75):
    """A bent limb along a curve through four points that gets thinner. It widens where it leaves the trunk."""
    a, b, c, d = (Vector(p) for p in points)
    rings, uvs, length, previous, frame = [], [], 0.0, None, None
    for row in range(rows + 1):
        t = row / rows
        s = 1 - t
        spot = a * s ** 3 + b * 3 * s * s * t + c * 3 * s * t * t + d * t ** 3
        way = ((b - a) * s * s + (c - b) * 2 * s * t + (d - c) * t * t).normalized()
        frame = (way.orthogonal() if frame is None else frame - way * frame.dot(way)).normalized()
        side = way.cross(frame)
        if previous is not None:
            length += (spot - previous).length
        previous = spot
        radius = start + (end - start) * t + start * flare * math.exp(-length / (start * 1.6))
        if not flare and row == 0:
            # It grows out of another branch, so it starts as a point inside of it.
            radius *= 0.15
        ring = []
        for i in range(sides + 1):
            angle = 2 * math.pi * (i % sides) / sides
            out = frame * math.cos(angle) + side * math.sin(angle)
            ring.append(spot + out * radius * (1 + 0.16 * noise.noise(out * 1.6 + spot * 0.9)))
        rings.append(ring)
        uvs.append([(0.1 + 0.4 * i / sides, length / 4.6 + 0.35) for i in range(sides + 1)])
    normals = smooth_normals(rings)
    if trunk is not None:
        # Near the trunk it takes the light like the trunk does, which hides the seam.
        for i, ring in enumerate(rings):
            for j, point in enumerate(ring):
                spot, out = trunk(point, 0.2)
                share = 1 - smooth(0.0, 0.22, (point - spot).length)
                mixed = Vector(normals[i][j]).lerp(out, share * 0.85)
                normals[i][j] = mixed.normalized()
    add_tube(part, rings, uvs, normals, material)


# ---------------------------------------------------------------- grass

def add_blade(part, at, way, length, width, lean, material, rows=5):
    """A thick blade that bends over, with a crease along the middle."""
    way, up = Vector((math.cos(way), math.sin(way), 0)), Vector((0, 0, 1))
    side = way.cross(up)
    rings = []
    for row in range(rows + 1):
        t = row / rows
        spot = Vector(at) + way * (lean * length * t ** 1.8) + up * (length * (t - 0.28 * lean * t * t)) - up * 0.06 * (1 - t)
        half = max(width * (1 - t) ** 0.7 * (0.8 + 0.7 * t), 0.001)
        ring = []
        for across, out in ((-1, 0.0), (0, -0.55), (1, 0.0), (0, 0.35)):
            normal = side * across * 0.5 + way * out * 0.6 + up * 0.75
            ring.append(part.vertex(spot + side * across * half + way * out * half, normal))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(4):
            j = (i + 1) % 4
            corners = [a[i], a[j], b[j], b[i]]
            # The normals point up to match the ground, so they can't say which side is out.
            middle = sum((part.points[k] for k in corners), Vector()) / 4
            axis = sum((part.points[k] for k in a + b), Vector()) / 8
            flat = (part.points[a[j]] - part.points[a[i]]).cross(part.points[b[i]] - part.points[a[i]])
            if flat.dot(middle - axis) < 0:
                corners = corners[::-1]
            part.faces.append(tuple(corners))
            part.uvs.append([(0.5, 0.5)] * 4)
            part.materials.append(material)
