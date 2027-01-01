"""UV layout and painted textures: hair strands, knit, stitches, skin and eyes, as one color, normal and roughness set."""
import math

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

# Texture space per material, compared with its real size.
SHARE = {"Hair": 1.35, "Knit": 1.1, "Collar": 1.35, "Shirt": 0.8, "Pants": 0.6, "Boot": 0.7, "Sole": 0.35, "Eye": 2.3}
SKIN_SHARE = 1.05
ROUGH = {"Skin": .62, "Lid": .58, "Lip": .45, "Nose": .50, "Mouth": .35, "Tongue": .30, "Teeth": .25, "Eye": .06, "Hair": .50,
         "Knit": .92, "Collar": .92, "Shirt": .92, "Pants": .88, "Boot": .48, "Sole": .80}
COLOR = {"Skin": "D2A077", "Lid": "BF8259", "Lip": "B8745A", "Nose": "D4835C", "Mouth": "3A1411", "Tongue": "B5524C",
         "Teeth": "F0E6D0", "Eye": "F3E9D6", "Cheek": "CC7850", "Hair": "2E261C", "Knit": "C4502B", "Collar": "C0A268", "Shirt": "A98A56",
         "Pants": "5F4A33", "Boot": "5A3320", "Sole": "2E2018"}


def linear(hex_color):
    return np.array([(int(hex_color[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)])


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


TABLE = np.random.default_rng(5).random((256, 256)) * 2 - 1


def noise(x, y):
    """Smooth noise between -1 and 1 with a cell size of 1."""
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    f, g = x - i, y - j
    f, g = f * f * (3 - 2 * f), g * g * (3 - 2 * g)
    a, b = TABLE[i % 256, j % 256], TABLE[(i + 1) % 256, j % 256]
    c, d = TABLE[i % 256, (j + 1) % 256], TABLE[(i + 1) % 256, (j + 1) % 256]
    return (a * (1 - f) + b * f) * (1 - g) + (c * (1 - f) + d * f) * g


# ---------------------------------------------------------------- layout

def lay_out(obj, part, share=SHARE, tight=True):
    """Give every face its place in the texture. Parts with pattern coordinates keep them as their shape."""
    mesh = obj.data
    pattern = mesh.uv_layers.new(name="Pattern")
    atlas = mesh.uv_layers.new(name="UVMap")
    flat = np.zeros((len(mesh.loops), 2))
    for poly, uv in zip(mesh.polygons, part.uv):
        if uv:
            flat[poly.loop_start:poly.loop_start + poly.loop_total] = uv
    mesh.uv_layers["Pattern"].data.foreach_set("uv", flat.ravel())
    mesh.uv_layers["UVMap"].data.foreach_set("uv", flat.ravel())
    mesh.uv_layers.active = mesh.uv_layers["UVMap"]
    mesh.uv_layers["UVMap"].active_render = True

    for o in bpy.context.selected_objects:
        o.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    mesh.polygons.foreach_set("select", [uv is None for uv in part.uv])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.uv.smart_project(angle_limit=math.radians(70), island_margin=0.002)
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    size = np.array([share.get(m, SKIN_SHARE) if uv else SKIN_SHARE for m, uv in zip(part.mat, part.uv)])
    uv = np.zeros(len(mesh.loops) * 2)
    mesh.uv_layers["UVMap"].data.foreach_get("uv", uv)
    per_loop = np.repeat(size, [p.loop_total for p in mesh.polygons])
    mesh.uv_layers["UVMap"].data.foreach_set("uv", (uv.reshape(-1, 2) * per_loop[:, None]).ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=0.0022, shape_method="CONCAVE" if tight else "AABB")
    bpy.ops.object.mode_set(mode="OBJECT")


def shade(part, rays=40, reach=0.22):
    """How open each point is to its surroundings, from 0 to 1."""
    v = np.array(part.v)
    normal = np.zeros_like(v)
    for f in part.f:
        n = np.cross(v[f[2]] - v[f[0]], v[f[-1]] - v[f[1]])
        for i in f:
            normal[i] += n
    normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-12)
    tree = BVHTree.FromPolygons([Vector(p) for p in v], part.f)
    k = np.arange(rays) + .5
    a, z = k * math.pi * (1 + 5 ** .5), np.sqrt(1 - k / rays)
    ball = np.stack([np.cos(a) * np.sqrt(1 - z * z), np.sin(a) * np.sqrt(1 - z * z), z], 1)
    out = np.ones(len(v))
    for i, (p, n) in enumerate(zip(v, normal)):
        t = np.cross(n, (1, 0, 0) if abs(n[0]) < .8 else (0, 1, 0))
        t /= max(np.linalg.norm(t), 1e-12)
        ways = ball @ np.stack([t, np.cross(n, t), n])
        start = Vector(p + n * .0015)
        hit = 0.0
        for d in ways:
            far = tree.ray_cast(start, Vector(d), reach)[3]
            if far is not None:
                hit += 1 - far / reach
        out[i] = 1 - hit / rays
    return out


# ---------------------------------------------------------------- painting

def paint(obj, part, size, pattern, dyed=None):
    """Returns color (sRGB), normal, roughness and where the material `dyed` is, as float arrays, bottom row first."""
    mesh = obj.data
    mesh.calc_loop_triangles()
    count = len(mesh.loop_triangles)
    loops, faces = np.zeros(count * 3, int), np.zeros(count, int)
    mesh.loop_triangles.foreach_get("loops", loops)
    mesh.loop_triangles.foreach_get("polygon_index", faces)
    loops = loops.reshape(-1, 3)
    corner = np.zeros(len(mesh.loops), int)
    mesh.loops.foreach_get("vertex_index", corner)
    uv, pat = np.zeros(len(mesh.loops) * 2), np.zeros(len(mesh.loops) * 2)
    mesh.uv_layers["UVMap"].data.foreach_get("uv", uv)
    mesh.uv_layers["Pattern"].data.foreach_get("uv", pat)
    uv, pat = uv.reshape(-1, 2) * size, pat.reshape(-1, 2)
    v, ao = np.array(part.v), shade(part)
    names = sorted(set(part.mat))
    mat = np.array([names.index(m) for m in part.mat])

    kind = np.full((size, size), -1, np.int16)
    data = np.zeros((size, size, 6), np.float32)    # pattern u v, position x y z, openness
    scale = np.ones((size, size), np.float32)
    for tri, face in zip(loops, faces):
        p = uv[tri]
        lo = np.maximum(np.floor(p.min(axis=0) - 1).astype(int), 0)
        hi = np.minimum(np.ceil(p.max(axis=0) + 1).astype(int), size - 1)
        e1, e2 = p[1] - p[0], p[2] - p[0]
        area = e1[0] * e2[1] - e1[1] * e2[0]
        if abs(area) < 1e-9:
            continue
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1) + .5, np.arange(lo[1], hi[1] + 1) + .5)
        dx, dy = gx - p[0, 0], gy - p[0, 1]
        b = (dx * e2[1] - dy * e2[0]) / area
        c = (dy * e1[0] - dx * e1[1]) / area
        soft = 0.6 / math.sqrt(abs(area)) if abs(area) > 1 else .5
        inside = (b >= -soft) & (c >= -soft) & (b + c <= 1 + soft)
        if not inside.any():
            continue
        b, c = b[inside][:, None], c[inside][:, None]
        y, x = gy[inside].astype(int), gx[inside].astype(int)
        i = corner[tri]
        attr = np.hstack([pat[tri], v[i], ao[i][:, None]])
        data[y, x] = attr[0] * (1 - b - c) + attr[1] * b + attr[2] * c
        kind[y, x] = mat[face]
        real = np.linalg.norm(np.cross(v[i[1]] - v[i[0]], v[i[2]] - v[i[0]]))
        scale[y, x] = math.sqrt(abs(area) / max(real, 1e-12))

    color = np.zeros((size, size, 3), np.float32)
    rough = np.full((size, size), .7, np.float32)
    height = np.zeros((size, size), np.float32)
    for n, name in enumerate(names):
        m = kind == n
        if m.any():
            color[m], height[m], rough[m] = pattern(name, data[m].astype(float))
    print("texture used %.0f%%, pixels per meter: %s" % (100 * (kind >= 0).mean(), {
        name: int(np.median(scale[kind == n])) for n, name in enumerate(names)}))

    # Grow every island a few pixels so its edges don't pick up the background.
    filled = kind >= 0
    dye = (kind == names.index(dyed)).astype(np.float32) if dyed else np.zeros((size, size), np.float32)
    for _ in range(10):
        for axis, move in ((0, 1), (0, -1), (1, 1), (1, -1)):
            from_there = np.roll(filled, move, axis) & ~filled
            for image in (color, height, rough, scale, dye):
                image[from_there] = np.roll(image, move, axis)[from_there]
            filled |= from_there
    color[~filled] = linear(COLOR["Skin"])
    d_y, d_x = np.gradient(height)
    normal = np.dstack([-d_x * scale, -d_y * scale, np.ones_like(height)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    return np.clip(color, 0, 1) ** (1 / 2.2), normal * .5 + .5, np.clip(rough, 0.04, 1), dye


def pattern(name, d, colors=COLOR):
    """Linear color, height in meters and roughness of one material, for pixels d = (u, v, x, y, z, openness)."""
    u, v, x, y, z, ao = d.T
    base = np.tile(linear(colors[name]), (len(u), 1))
    height, tone = np.zeros(len(u)), np.ones(len(u))
    rough = np.full(len(u), ROUGH[name])
    shadow = .40 + .60 * np.clip(ao * 1.12, 0, 1)

    if name == "Hair":
        # Strands follow each lock and wander a little.
        w = u + .0022 * noise(u * 45, v * 16) + .0010 * noise(u * 130 + 9, v * 45)
        thick = noise(w * 250, v * 2.2)
        fine = noise(w * 520 + 31, v * 4)
        groove = np.abs(noise(w * 125 + 7, v * 1.6))
        height = .0008 * thick + .0006 * fine + .0013 * np.minimum(groove * 4, 1)
        light = np.clip(.5 + .42 * thick + .30 * fine, 0, 1)[:, None]
        base = linear("17130E") * (1 - light) + linear("4C3E2A") * light
        tone = .55 + .45 * np.minimum(groove * 4, 1)
        rough = rough + .10 * fine
    elif name == "Knit":
        # Cables: two ropes that cross, between columns of ribs. Hem and cuffs are plain ribs.
        wide = .058
        col = (u / wide) % 1
        in_cable = step(.0, .03, col) * (1 - step(.55, .58, col))
        c = np.clip(col / .58, 0, 1) - .5
        turn = v / .058 * 2 * math.pi
        a, b = .25 * np.sin(turn), -.25 * np.sin(turn)
        rope_a = np.sqrt(np.clip(1 - ((c - a) / .23) ** 2, 0, 1)) * (.78 + .22 * np.cos(turn))
        rope_b = np.sqrt(np.clip(1 - ((c - b) / .23) ** 2, 0, 1)) * (.78 - .22 * np.cos(turn))
        cable = np.maximum(rope_a, rope_b)
        lean = np.where(rope_a > rope_b, 1, -1) * np.cos(turn)
        rib = np.abs(np.sin((col - .58) / .42 * math.pi * 3)) ** .7
        body = in_cable * cable + (1 - in_cable) * rib * .55
        edge = 1 - step(.690, .698, z) * (np.abs(x) < .2) - (np.abs(x) >= .2)
        edge = np.maximum(edge, (np.abs(x) > .33) * (1 - step(.765, .775, z)))
        body = body * (1 - edge) + edge * np.abs(np.sin(u / .0105 * math.pi)) ** .7 * .5
        yarn = np.abs(np.sin((v + lean * in_cable * (c * .02) + np.abs(((u / .0062) % 1) - .5) * .005) / .0046 * math.pi))
        height = .0062 * body + .0011 * yarn + .0004 * noise(u * 700, v * 700)
        tone = (.52 + .48 * np.clip(body, 0, 1)) * (.80 + .20 * yarn) * (1 + .08 * noise(u * 60, v * 60))
        base = base * (1 - .25 * (1 - np.clip(body, 0, 1)))[:, None] ** np.array([.4, 1.2, 1.2])
    elif name in ("Collar", "Shirt"):
        if name == "Collar":
            # Rows of round stitches, every second row moved by half.
            row = v / .0056
            col = u / .0075 + .5 * (np.floor(row) % 2)
            bump = np.sqrt(np.clip(1 - ((col % 1 - .5) / .5) ** 2 * .9 - ((row % 1 - .5) / .5) ** 2 * .9, 0, 1))
            height = .0021 * bump
        else:
            bump = np.abs(np.sin(u / .0065 * math.pi)) ** .6 * (.85 + .15 * np.abs(np.sin(v / .004 * math.pi)))
            height = .0016 * bump
        tone = (.60 + .40 * bump) * (1 + .10 * noise(u * 90, v * 90))
        height += .0003 * noise(u * 800, v * 800)
    elif name == "Pants":
        wale = np.abs(np.sin(u / .0085 * math.pi)) ** .6
        height = .0013 * wale + .0002 * noise(u * 600, v * 600)
        tone = (.68 + .32 * wale) * (1 + .12 * noise(u * 25, v * 12))
    elif name in ("Boot", "Sole"):
        grain = noise(x * 260 + z * 90, y * 260 + z * 120)
        height = .0004 * grain
        tone = 1 + .10 * noise(x * 30, y * 30 + z * 25) + .05 * grain
        if name == "Boot":
            welt = np.exp(-((z - .016) / .0035) ** 2)
            height, tone = height - .0010 * welt, tone * (1 - .45 * welt)
            rough = rough + .1 * grain
    elif name == "Eye":
        r = np.sqrt(u ** 2 + v ** 2)
        front = y < -.05
        soft = .0004
        iris = (1 - step(.0232 - soft, .0232 + soft, r)) * front
        ring = np.arctan2(v, u)
        brown = (linear("3B2416") * (.75 + .35 * noise(ring * 9 + 50, r * 60))[:, None])
        brown = brown * (1 - .7 * step(.0185, .0232, r))[:, None]
        pupil = (1 - step(.0165 - .002, .0165 + .002, r))[:, None]
        brown = brown * (1 - pupil) + linear("0B0706") * pupil
        base = base * (1 - iris[:, None]) + brown * iris[:, None]
        shadow = .72 + .28 * np.clip(ao * 1.15, 0, 1)
    elif name in ("Mouth", "Tongue", "Teeth"):
        shadow = .35 + .65 * ao
        if name == "Mouth":     # fades in from the lips
            inside = step(-.1535, -.1470, y)[:, None]
            base = linear(colors["Lip"]) * (1 - inside) + base * inside
        if name == "Tongue":
            height = .0004 * noise(x * 500, y * 500)
        if name == "Teeth":
            gap = np.exp(-((np.abs((np.abs(x) / .0105) % 1 - .5) - .5) / .06) ** 2)
            height, tone = -.0008 * gap, 1 - .35 * gap
    else:   # Skin, Lid, Lip, Nose: painted resin with a warm blush, faint blotches and a few freckles
        h = z - 1.25
        blotch = noise(x * 28 + 7, z * 28 + y * 20) * .6 + noise(x * 75, z * 75 + y * 60) * .4
        tone = 1 + .045 * blotch
        height = .00012 * noise(x * 420 + y * 200, z * 420)
        front = step(-.05, -.12, y)
        cheek = np.exp(-(((np.abs(x) - .098) / .042) ** 2 + ((h - .150) / .040) ** 2)) * front
        ear = step(.162, .176, np.abs(x)) * step(.085, .11, h) * (1 - step(.215, .24, h))
        under_eye = np.exp(-(((np.abs(x) - .093) / .042) ** 2 + ((h - .176) / .012) ** 2)) * front
        chin = np.exp(-((x / .11) ** 2 + ((h - .04) / .05) ** 2)) * front
        hand = step(.86, .74, z) * (np.abs(x) > .3)
        warm = np.clip(.42 * cheek + .45 * ear + .28 * under_eye + .12 * chin + .22 * hand, 0, 1)[:, None]
        if name != "Nose":
            # Eyelids and lips are painted by distance, not by face, so their edges stay soft when they stretch.
            lid = np.hypot((np.abs(x) - .093) / .0345, (h - .217) / .0295)
            lid = ((1 - step(1.03, 1.24, lid)) * front)[:, None]
            lip = np.hypot(x / .0472, (h - .050 + .004 * (x / .045) ** 2) / .0192)
            lip = ((1 - step(1.02, 1.22, lip)) * front)[:, None]
            base = np.tile(linear(colors["Skin"]), (len(u), 1))
            base = base * (1 - warm) + linear(colors["Cheek"]) * warm
            base = base * (1 - lid) + linear(colors["Lid"]) * lid
            base = base * (1 - lip) + linear(colors["Lip"]) * lip
            rough = np.full(len(u), ROUGH["Skin"]) - .15 * lip[:, 0]
            cell_x, cell_z = np.floor(x / .0125), np.floor(h / .0125)
            seed = TABLE[(cell_x.astype(int) * 7 + 90) % 256, (cell_z.astype(int) * 13 + 40) % 256]
            other = TABLE[(cell_x.astype(int) * 5 + 11) % 256, (cell_z.astype(int) * 3 + 77) % 256]
            far = np.hypot(x / .0125 % 1 - .5 - .25 * other, h / .0125 % 1 - .5 - .25 * seed) * .0125
            spots = (seed > .72) * (1 - step(.0007, .0016, far)) * front * (h > .03) * (h < .21)
            tone = tone * (1 - .32 * spots)
        rough = rough + .05 * blotch
    return base * (tone * shadow)[:, None], height, rough


# ---------------------------------------------------------------- material

def to_image(name, array, path, color):
    size = array.shape[0]
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)
    image = bpy.data.images.new(name, size, size, alpha=False)
    image.colorspace_settings.name = "sRGB" if color else "Non-Color"
    pixels = np.ones((size, size, 4), np.float32)
    pixels[..., :3] = array if array.ndim == 3 else array[..., None]
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    return image


def dress(obj, part, name, folder, size, pattern=pattern, share=SHARE, dyed=None, tight=True):
    """Lay out, paint and give the object its single material. Textures are written next to the .blend.

    Another character can bring its own pattern() and its own share of the texture for each material. `dyed` is the material
    that takes the color of the player. Where it is goes to <name>_Dyed.png.
    Without `tight` the layout is much faster and wastes more of the texture, which is enough to try things.
    """
    lay_out(obj, part, share, tight)
    color, normal, rough, dye = paint(obj, part, size, pattern, dyed)
    if dyed:
        to_image(name + "_Dyed", dye.reshape(size // 2, 2, size // 2, 2).mean(axis=(1, 3)), "%s/%s_Dyed.png" % (folder, name), False)
    images = [to_image("%s_%s" % (name, kind), array, "%s/%s_%s.png" % (folder, name, kind), kind == "BaseColor")
              for kind, array in (("BaseColor", color), ("Normal", normal), ("Roughness", rough))]
    mesh = obj.data
    mesh.uv_layers.remove(mesh.uv_layers["Pattern"])
    old = bpy.data.materials.get(name)
    if old:
        bpy.data.materials.remove(old)
    material = bpy.data.materials.new(name)
    if material.node_tree is None:
        material.use_nodes = True
    tree = material.node_tree
    shader = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    nodes = []
    for n, image in enumerate(images):
        node = tree.nodes.new("ShaderNodeTexImage")
        node.image, node.location = image, (-700, 300 - 300 * n)
        nodes.append(node)
    bump = tree.nodes.new("ShaderNodeNormalMap")
    bump.location = (-350, 0)
    tree.links.new(nodes[0].outputs["Color"], shader.inputs["Base Color"])
    tree.links.new(nodes[1].outputs["Color"], bump.inputs["Color"])
    tree.links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    tree.links.new(nodes[2].outputs["Color"], shader.inputs["Roughness"])
    material.use_backface_culling = True
    mesh.materials.clear()
    mesh.materials.append(material)
    mesh.polygons.foreach_set("material_index", [0] * len(mesh.polygons))
    mesh.update()
    return material
