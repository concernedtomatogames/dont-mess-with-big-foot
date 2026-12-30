"""Paints the texture of Bigfoot's boat, with its normal map. Each timber of boat.py has its own strip: long fibers, knots,
light worn edges and nails. Then come the things that know where they are on the boat: the shape of his feet worn into the
floor, his place on the seat, the wet line of the water, and a baked shade where little light gets in.

Run headless from the repository root, and then make the model:
  blender -b --factory-startup -P ArtSource/Forest/paint_boat.py
  blender -b --factory-startup -P ArtSource/Forest/forest_models.py -- Boat --force
"""
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import boat  # noqa: E402
from paint_textures import PALETTE, color, mix, noise, normals, save, step  # noqa: E402

SIZE = boat.SIZE
FUR = [np.array([int(one[i:i + 2], 16) / 255 for i in (0, 2, 4)]) for one in PALETTE["fur"]]


def lumps(s, v, along, across, seed):
    """Noise with this many lumps in a meter."""
    return noise(s / 7.3, v / 7.3, max(round(7.3 * along), 1), max(round(7.3 * across), 1), seed)


# ---------------------------------------------------------------- where each pixel is

def maps(part):
    """The point of the boat and the direction it looks to, for every pixel of the texture."""
    place, facing = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
    points, ways = np.array(part.points), np.array(part.normals)
    for face, uvs, material in zip(part.faces, part.uvs, part.materials):
        if material != boat.WOOD:
            continue
        for k in range(1, len(face) - 1):
            corners = [face[0], face[k], face[k + 1]]
            flat = np.array([uvs[0], uvs[k], uvs[k + 1]]) * SIZE - 0.5
            low, high = np.floor(flat.min(0) - 1.5).astype(int), np.ceil(flat.max(0) + 1.5).astype(int) + 1
            low, high = np.maximum(low, 0), np.minimum(high, SIZE)
            a, b, c = flat
            area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
            if abs(area) < 1e-6:
                continue
            x, y = np.meshgrid(np.arange(low[0], high[0]), np.arange(low[1], high[1]))
            q = ((x - a[0]) * (c[1] - a[1]) - (y - a[1]) * (c[0] - a[0])) / area
            r = ((b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0])) / area
            # A little past the edges, for the pixels that the triangle only touches.
            soft = 1.5 * max(np.linalg.norm(b - a), np.linalg.norm(c - b), np.linalg.norm(a - c)) / abs(area)
            soft = min(soft, 0.5)
            inside = (q > -soft) & (r > -soft) & (q + r < 1 + soft)
            exact = (q >= 0) & (r >= 0) & (q + r <= 1)
            block = np.s_[low[1]:high[1], low[0]:high[0]]
            inside &= exact | (np.abs(facing[block]).sum(-1) == 0)
            share = np.stack([1 - q - r, q, r], -1)[inside]
            place[block][inside], facing[block][inside] = share @ points[corners], share @ ways[corners]
    return place, facing / np.maximum(np.linalg.norm(facing, axis=-1, keepdims=True), 1e-6)


def bake_shade(part):
    """1 where all the light gets in and 0 where none does."""
    def plain(name):
        made = bpy.data.materials.new(name)
        made.use_nodes = True
        node = made.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = image
        made.node_tree.nodes.active = node
        return made

    image = bpy.data.images.new("Shade", SIZE, SIZE, float_buffer=True, is_data=True)
    scene = bpy.context.scene
    obj = part.build("Boat", plain)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 32
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.light_settings.distance = 0.45
    bpy.ops.object.bake(type="AO", margin=boat.PAD)
    shade = np.empty(SIZE * SIZE * 4, np.float32)
    image.pixels.foreach_get(shade)
    shade = shade.reshape(SIZE, SIZE, 4)[..., 0]
    # The grain of few samples would look like dirt.
    for axis in (0, 1, 0, 1):
        shade = (np.roll(shade, 1, axis) + 2 * shade + np.roll(shade, -1, axis)) / 4
    return np.clip(shade, 0, 1)


# ---------------------------------------------------------------- strips

BASE = {"plank": ("barkLight", "bark", .42), "timber": ("bark", "barkLight", .28), "floor": ("barkLight", "bark", .22), "seat": ("barkLight", "bark", .12),
        "oar": ("wood", "tan", .40)}


def wood(strip, s, v):
    """Color and height of a timber."""
    seed, random = strip.seed * 13, np.random.default_rng(strip.seed)
    s, start = s + strip.seed * 0.83, strip.seed * 0.83
    push, ring, hollow = np.zeros_like(s), np.zeros_like(s), np.zeros_like(s)
    if strip.kind != "oar":
        for low, high in strip.sides:
            if high - low < 0.07:
                continue
            for _ in range(random.poisson(strip.length * 0.62)):
                # A knot parts the fibers, like the one of the trees.
                size = random.uniform(.014, .024) * min((high - low) / .16, 1.25)
                x = (s - start - random.uniform(.08, .92) * strip.length) / (size * 1.7)
                y = (v - low - (high - low) * random.uniform(.25, .75)) / size
                far = np.hypot(x, y)
                push += size * 1.1 * np.sign(y) * np.exp(-(far / 1.9) ** 2) * np.minimum(np.abs(y) * 2, 1)
                ring = np.maximum(ring, np.exp(-((far - 1) / .28) ** 2))
                hollow = np.maximum(hollow, 1 - step(.35, .85, far))
    bend = v - push + .013 * lumps(s, v, 1.1, 3, seed + 1) + .004 * lumps(s, v, 4, 9, seed + 2)
    wide, thin = lumps(s, bend, .7, 17, seed + 3), lumps(s, bend, 1.5, 48, seed + 4)
    grain = lumps(s, bend, 4, 125, seed + 5)
    where = step(-.15, .45, lumps(s, bend, 1.6, 7, seed + 6))
    groove = np.exp(-(wide / .10) ** 2) * where
    scratch = np.exp(-(thin / .13) ** 2) * step(0, .5, lumps(s, v, 2.4, 9, seed + 7))
    calm = 1 - np.maximum(ring, hollow)
    height = calm * (.40 * wide + .16 * thin - .75 * groove - .22 * scratch) + .07 * grain + .45 * ring - .5 * hollow

    first, second, most = BASE[strip.kind]
    tone = strip.more.get("tone", 0.0)
    patch = lumps(s, v, 1.3, 5, seed + 8)
    paint = mix(color(first), color(second), np.clip(most + .30 * patch, 0, 1))
    paint = mix(paint, color("tan" if tone > 0 else "barkDark"), np.full(s.shape, abs(tone) * (.24 if tone > 0 else .34)))
    paint = mix(paint, color("tan"), np.clip(.34 * wide + .20 * thin + .12 * grain, 0, 1) * .42)
    paint = mix(paint, color("barkDark"), np.clip(-.30 * wide - .18 * thin - .12 * grain, 0, 1))
    paint = mix(paint, color("barkDark"), np.clip(calm * (.60 * groove + .26 * scratch) + .62 * hollow, 0, 1))
    paint = mix(paint, color("tan"), .30 * ring)

    if strip.more.get("bevel"):
        # The paint of time: edges rubbed light, with a darker line of dirt next to them.
        far = np.full(s.shape, 9.0)
        for low, high in strip.sides:
            if high > low:
                far = np.where((v > low - .03) & (v < high + .03), np.minimum(far, np.minimum(v - low, high - v)), far)
        far = np.minimum(far, np.minimum(s - start, start + strip.length - s) - .006)
        rough = .001 + .009 * lumps(s, v, 2.2, 3, seed + 9) + .004 * lumps(s, v, 14, 14, seed + 10)
        worn = (1 - step(0, .012, far - rough)) * (.55 + .45 * lumps(s, v, 1.7, 2, seed + 12))
        paint = mix(paint, color("barkDark"), .14 * np.exp(-((far - rough - .020) / .014) ** 2))
        paint = mix(paint, mix(color("tan"), color("cream"), np.full(s.shape, .12)), .62 * worn)
        height -= .25 * worn
    for at, side, share in strip.more.get("nails", ()):
        low, high = strip.sides[side]
        far = np.hypot(s - start - at, v - low - (high - low) * share)
        paint = mix(paint, color("barkDark"), .55 * np.exp(-(far / .021) ** 2))
        paint = mix(paint, color("barkDark") * .62, 1 - step(.0095, .0135, far))
        paint = mix(paint, color("rock"), .55 * np.exp(-(np.hypot(s - start - at + .003, v - low - (high - low) * share - .003) / .0045) ** 2))
        height = height * step(.010, .022, far) - .5 * np.exp(-((far - .015) / .005) ** 2)
    if strip.kind == "oar" and strip.more.get("grip") is not None:
        along = s - start
        if strip.more["grip"]:
            # Dark and smooth where his hand goes.
            hand = 1 - step(strip.more["grip"] - .02, strip.more["grip"] + .01, along)
            paint = mix(paint, color("bark"), .55 * hand)
        edge = strip.length - along + .05 * lumps(s, v, 3, 8, seed + 11)
        paint = mix(paint, color("cream"), .38 * (1 - step(.02, .10, edge)))
        blade = step(0, .15, along - strip.more["blade"])
        paint = mix(paint, color("tan"), .28 * blade)
    return paint, height


def end_grain(strip, s, v):
    """The cut of a timber: a few rings around a middle that lies off to one side."""
    random = np.random.default_rng(strip.seed)
    size = max(strip.length, strip.height)
    x, y = s - strip.length * random.uniform(.2, .8), v + size * random.uniform(.1, .5)
    far = np.hypot(x, y) + .006 * lumps(s, v, 12, 12, strip.seed)
    line = (.5 + .5 * np.cos(far * 2 * np.pi / .021)) ** 3
    paint = mix(color("tan"), color("wood"), .35 + .55 * line)
    edge = np.minimum.reduce([s, strip.length - s, v, strip.height - v])
    return mix(paint, color("bark"), .35 * (1 - step(0, .012, edge))), -.3 * line


def pot(strip, s, v):
    """Red, with a cream band around it and the rim rubbed light."""
    wave = .006 * lumps(s, v, 5, 6, strip.seed)
    paint = mix(color("cap"), color("red"), .5 + .5 * lumps(s, v, 5, 5, strip.seed + 1))
    band = step(.088, .092, s + wave) * (1 - step(.182, .186, s + wave))
    chips = step(.30, .42, lumps(s, v, 16, 16, strip.seed + 2) + .25 * lumps(s, v, 45, 45, strip.seed + 3))
    paint = mix(paint, color("cream") * .96, band * (1 - .75 * chips))
    rim = np.exp(-((s - .338) / .012) ** 2) + np.exp(-((s - .005) / .010) ** 2)
    paint = mix(paint, color("tan"), np.clip(rim, 0, 1) * (.35 + .3 * lumps(s, v, 9, 9, strip.seed + 4)))
    return paint, .10 * lumps(s, v, 9, 9, strip.seed + 5)


def fur(strip, s, v):
    """Strands that run together towards the tip, like on Bigfoot. See paint_strands in build_bigfoot.py."""
    t = np.clip(s / strip.length, 0, 1)
    narrow = np.interp(t, [0, .14, .32, .55, .78, 1], [.62, .92, 1, .8, .46, .10])
    across = (v / strip.height - .5) / narrow
    seed = strip.seed * 7
    u = across * .05 + .004 * lumps(s, v, 9, 9, seed)
    thick, fine = lumps(s, u, 3, 95, seed + 1), lumps(s, u, 5, 230, seed + 2)
    groove = np.minimum(np.abs(lumps(s, u, 2.5, 45, seed + 3)) * 5, 1)
    light = np.clip(.5 + .45 * thick + .25 * fine, 0, 1)
    base = FUR[strip.more["shade"]]
    paint = mix(base * (.72, .67, .62), np.minimum(base * (1.24, 1.26, 1.24), 1), light)
    tone = (.74 + .26 * groove) * (.58 + .42 * step(0, .45, t)) * (1 + .16 * step(.5, 1, t))
    return paint * tone[..., None], .5 * groove + .25 * thick


# ---------------------------------------------------------------- the whole boat

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    part, strips = boat.make()
    place, facing = maps(part)
    shade = bake_shade(part)
    paint = np.tile(color("bark"), (SIZE, SIZE, 1))
    height, shape, outer = np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE), "U6"), np.zeros((SIZE, SIZE), bool)
    for strip in strips:
        x0, y0 = int(strip.at[0]) - boat.PAD, int(strip.at[1]) - boat.PAD
        x1 = min(int(np.ceil(strip.at[0] + strip.length * strip.scale)) + boat.PAD, SIZE)
        y1 = min(int(np.ceil(strip.at[1] + strip.height * strip.scale)) + boat.PAD, SIZE)
        x, y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        s, v = (x - strip.at[0]) / strip.scale, (y - strip.at[1]) / strip.scale
        block = np.s_[y0:y1, x0:x1]
        paint[block], height[block] = {"end": end_grain, "pot": pot, "fur": fur}.get(strip.kind, wood)(strip, s, v)
        shape[block] = strip.kind
        if strip.more.get("outer"):
            # The post of the bow shows three of its sides.
            outer[block] = (v < strip.sides[0][1] + strip.more["bevel"]) | (strip.kind == "timber")

    x, y, z = place[..., 0], place[..., 1], place[..., 2]
    up = facing[..., 2]
    small = lumps(x, y, 7, 7, 501) * .6 + lumps(x, y, 19, 19, 502) * .4
    polished = mix(color("tan"), color("cream"), np.full(x.shape, .25))

    # His feet wore the floor smooth and light, and pushed the dirt to the outside.
    foot = boat.foot_shade(x, y) + .007 * small
    floor = (shape == "floor") & (up > .3)
    worn = step(-.004, .014, foot) * floor
    paint = mix(paint, color("barkDark"), .50 * floor * np.exp(-((foot + .017) / .016) ** 2))
    paint = mix(paint, polished, .74 * worn * (1 - .16 * step(.02, .16, foot)))
    height = height * (1 - .75 * worn) - 1.3 * worn

    # The same happened to the seat, in two round places.
    seat = (shape == "seat") & (up > .3) & (y < 1)
    sat = np.minimum(1 - np.hypot((np.abs(x) - .20) / .27, (y - boat.SEAT[0]) / .25), 1) + .10 * small
    worn = step(-.02, .16, sat) * seat
    paint = mix(paint, color("barkDark"), .30 * seat * np.exp(-((sat + .10) / .08) ** 2))
    paint = mix(paint, polished, .62 * worn)
    height *= 1 - .7 * worn
    # And cracked it, from the front edge.
    front = boat.SEAT[0] - .295
    for start, reach, lean in ((.13, .235, .30), (-.20, .13, -.35), (.36, .10, .2)):
        deep = np.clip((y - front) / reach, 0, 1)
        jag = .022 * lumps(y, x * 0 + start, 13, 1, 503) + .010 * lumps(y, x * 0 + start, 37, 1, 506)
        far = np.abs(x - start - lean * (y - front) - jag)
        half = .010 * (1 - deep) ** .7
        crack = (shape == "seat") & (y < front + reach)
        paint = mix(paint, polished, .55 * crack * np.exp(-((far - half - .006) / .006) ** 2))
        paint = mix(paint, color("barkDark") * .42, crack * (1 - step(half * .6, half + .003, far)))
        height -= 1.5 * crack * (1 - step(half * .6, half + .003, far))

    # Outside, the lower planks stay wet: darker, with a little green, up to an uneven line.
    line = .27 - .035 * y + .030 * lumps(x + y, z, 1.6, 1, 504) + .012 * lumps(x + y, z, 7, 1, 505)
    wet = outer * (1 - step(-.012, .012, z - line))
    paint = mix(paint, mix(color("barkDark"), color("grassDark"), np.full(x.shape, .30)), .48 * wet)
    paint = mix(paint, color("cream"), .30 * outer * np.exp(-((z - line - .012) / .009) ** 2))

    # Less light in the corners, in the warm brown of the shade of the trees.
    soft = np.where(shape == "fur", 1, step(.02, .92, shade))
    paint = paint * mix(np.array([.44, .31, .27]), np.array([1.0, 1.0, 1.0]), soft)
    paint = paint * (1 + .06 * np.where(np.abs(facing).sum(-1) > 0, up, 0))[..., None]
    save("Autumn_Boat", paint)
    save("Autumn_Boat_Normal", normals(height, 1.25), False)


main()
