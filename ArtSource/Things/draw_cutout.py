"""Draws the cardboard Bigfoot: a pose of the real one, printed in a few flat inks with a dark outline and dots, like an
advertisement of the seventies. Makes Autumn_Cutout, its normal map, and cutout.json with the outline that things.py cuts.

Run headless from the repository root, and then build_things.py:
  blender -b Assets/Meshes/Characters/BigFoot/BigFoot.blend -P ArtSource/Things/draw_cutout.py
"""
import json
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Forest")]
from paint_textures import color, grid, mix, noise, normals, save, step  # noqa: E402

SIZE = 1024
HIGH = 3.4          # the meters that the picture covers
COLUMNS = SIZE * 3 // 4    # the picture takes three quarters of the texture, and the back of it the rest
BORDER = .055       # meters of cream paper around him
FUR = ["6B3416", "874A1D", "A8632A", "C98240", "E0A560"]


def turn(skeleton, bone, axis, degrees):
    """Turns a bone around an axis of the world that goes through its head."""
    bpy.context.view_layer.update()
    one = skeleton.pose.bones["mixamorig:" + bone]
    world = skeleton.matrix_world @ one.matrix
    at = world.translation.copy()
    spin = Matrix.Translation(at) @ Matrix.Rotation(math.radians(degrees), 4, axis) @ Matrix.Translation(-at)
    one.matrix = skeleton.matrix_world.inverted() @ spin @ world


def pose():
    """One hand on his hip and the other one up, to say hello."""
    skeleton = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    turn(skeleton, "LeftArm", "Y", 48)
    turn(skeleton, "LeftForeArm", "Y", 82)
    turn(skeleton, "RightArm", "Y", 20)
    turn(skeleton, "RightForeArm", "Y", 78)
    turn(skeleton, "RightHand", "Y", -14)
    turn(skeleton, "Head", "Y", -7)
    for side, way in (("Left", 1), ("Right", -1)):
        turn(skeleton, side + "UpLeg", "Y", -4 * way)
    for obj in bpy.data.objects:
        obj.hide_render = obj.name != "BigFoot_LOD0"
        if obj.name == "BigFoot_LOD0" and obj.data.shape_keys and "Happy" in obj.data.shape_keys.key_blocks:
            obj.data.shape_keys.key_blocks["Happy"].value = 1


def picture():
    scene = bpy.context.scene
    for obj in [o for o in bpy.data.objects if o.type in ("LIGHT", "CAMERA")]:
        bpy.data.objects.remove(obj)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type, camera.data.ortho_scale = "ORTHO", HIGH
    camera.location, camera.rotation_euler = (0, -12, HIGH / 2 - .10), (math.pi / 2, 0, 0)
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.0
    sun.rotation_euler = Vector((.55, .75, -.8)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(sun)
    world = scene.world = bpy.data.worlds.new("World")
    world.use_nodes = True
    back = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    back.inputs[0].default_value, back.inputs[1].default_value = (1, .95, .88, 1), .75
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = SIZE, SIZE, 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    path = scene.render.filepath = os.path.join(tempfile.gettempdir(), "cutout-bigfoot.png")
    bpy.ops.render.render(write_still=True)
    image = bpy.data.images.load(path)
    pixels = np.empty(SIZE * SIZE * 4, np.float32)
    image.pixels.foreach_get(pixels)
    os.remove(path)
    return pixels.reshape(SIZE, SIZE, 4)


def blur(a, times=1):
    for _ in range(times):
        for axis in (0, 1):
            a = (np.roll(a, 1, axis) + 2 * a + np.roll(a, -1, axis)) / 4
    return a


def grow(mask, pixels):
    """How far each pixel is from the mask, up to this many."""
    far = np.where(mask, 0.0, 1e3)
    for _ in range(pixels):
        for axis in (0, 1):
            far = np.minimum(far, np.minimum(np.roll(far, 1, axis), np.roll(far, -1, axis)) + 1)
        diagonal = np.minimum.reduce([np.roll(far, (a, b), (0, 1)) for a in (1, -1) for b in (1, -1)])
        far = np.minimum(far, diagonal + math.sqrt(2))
    return far


def outline(mask):
    """The border of the mask, seen from its middle line outwards: first its pixels in order, then only the corners that matter."""
    padded = np.pad(mask, 1)
    start = tuple(np.argwhere(padded)[0])
    ways = [(0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (-1, 1)]
    at, way, ring = start, 6, [start]
    while True:
        for k in range(8):
            one = (way + 6 + k) % 8
            after = (at[0] + ways[one][0], at[1] + ways[one][1])
            if padded[after]:
                at, way = after, one
                break
        if at == start and len(ring) > 20:
            break
        ring.append(at)

    def simple(points, error):
        if len(points) < 3:
            return points
        a, b = points[0], points[-1]
        line = b - a
        away = np.abs(np.cross(line, points - a)) / max(np.hypot(*line), 1e-9) if np.hypot(*line) > 1e-9 else np.hypot(*(points - a).T)
        k = int(np.argmax(away))
        if away[k] < error:
            return np.array([a, b])
        return np.vstack([simple(points[:k + 1], error)[:-1], simple(points[k:], error)])

    ring = np.array(ring, float)[:, ::-1] - 1
    half = len(ring) // 2
    return np.vstack([simple(ring[:half + 1], 4.0)[:-1], simple(np.vstack([ring[half:], ring[:1]]), 4.0)[:-1]])


def main():
    pose()
    shot = picture()
    alpha = shot[..., 3]
    u, v = grid(SIZE, SIZE)
    solid = alpha > .5
    rgb = blur(shot[..., :3] / np.maximum(alpha, 1e-3)[..., None], 2)
    light = rgb @ np.array([.35, .5, .15])
    warm = rgb[..., 0] - rgb[..., 2]

    # Five flat inks. Their limits follow the brush, not the light, and dots of the darker one soften them.
    wave = .035 * noise(u, v, 40, 40, 3) + .02 * noise(u, v, 90, 90, 4)
    dots = .5 + .5 * np.cos((u + v) * np.pi * 2 * 62) * np.cos((u - v) * np.pi * 2 * 62)
    inks = [np.array([int(one[i:i + 2], 16) / 255 for i in (0, 2, 4)]) for one in FUR]
    low, high = np.percentile(light[solid], (2, 98))
    tone = (light - low) / (high - low) + wave
    paint = np.tile(inks[0], (SIZE, SIZE, 1))
    for limit, ink in zip((.10, .33, .58, .82), inks[1:]):
        paint = mix(paint, ink, step(-.012, .012, tone - limit - .07 * (dots - .5)))
    # His face, his hands and his eyes keep their own colors, a little stronger.
    bright = step(.50, .62, light) * step(.10, .2, warm)
    vivid = np.clip((rgb - .5) * 1.12 + .52, 0, 1)
    flat = np.round(vivid * 9) / 9
    top = step(.60, .66, v)
    paint = mix(paint, .5 * flat + .5 * vivid, np.clip(top * np.maximum(bright, (light < .13) * 1.0), 0, 1))

    # Ink lines where the light or the shape changes at once.
    edge = np.hypot(np.roll(light, 2, 0) - np.roll(light, -2, 0), np.roll(light, 2, 1) - np.roll(light, -2, 1))
    paint = mix(paint, color("barkDark") * .8, .8 * step(.16, .30, edge + .05 * noise(u, v, 60, 60, 6)) * solid)
    far = grow(solid, int(BORDER / HIGH * SIZE) + 14)
    inner = grow(~solid, 8)
    paint = mix(paint, color("barkDark") * .8, (1 - step(3.0, 5.0, inner)) * solid)

    # Cream paper around him, yellow with the years.
    paper = mix(color("cream"), color("tan"), np.clip(.25 + .4 * noise(u, v, 6, 6, 8) + .15 * noise(u, v, 70, 70, 9), 0, 1))
    paint = np.where(solid[..., None], paint, paper)
    fade = .10 + .10 * noise(u, v, 4, 4, 10)
    paint = mix(paint, color("cream"), np.clip(fade, 0, 1))
    # It was folded twice to get it into the van, and the ink is gone there.
    height = np.zeros_like(u)
    for at, lean in ((.36, .010), (.66, -.014)):
        line = np.abs(v - at - lean * (u - .5) - .002 * noise(u, v, 30, 3, 11))
        worn = np.exp(-(line / .0030) ** 2) * np.clip(.7 + .6 * noise(u, v, 50, 50, 12), 0, 1)
        paint = mix(paint, color("cream"), .75 * worn)
        paint = mix(paint, color("barkDark"), .16 * np.exp(-((line - .008) / .006) ** 2))
        height -= 2.0 * np.exp(-(line / .004) ** 2)

    # The cut follows the cream paper, and the feet stand on a flat piece.
    reach = int(BORDER / HIGH * SIZE)
    cut = far < reach
    bottom = int(np.argmax(solid.any(1)))
    columns = np.flatnonzero(solid[bottom:bottom + 60].any(0))
    cut[bottom - reach // 2:bottom + 40, columns[0] - 8:columns[-1] + 8] = True
    cut[:bottom - reach // 2] = False
    ring = outline(blur(cut.astype(float), 10) > .5)

    # The picture goes on the left, and plain cardboard on the right.
    first = (SIZE - COLUMNS) // 2
    if ring[:, 0].min() < first or ring[:, 0].max() > first + COLUMNS:
        raise SystemExit("He doesn't fit: " + str((ring[:, 0].min(), ring[:, 0].max(), first)))
    result = np.zeros((SIZE, SIZE, 3))
    result[:, :COLUMNS] = paint[:, first:first + COLUMNS]
    a, b = grid(SIZE - COLUMNS, SIZE)
    patch = .6 * noise(a, b, 3, 9, 20) + .4 * noise(a, b, 9, 30, 21)
    wave = np.cos(a * 2 * np.pi * 26)
    back = mix(color("cardboard"), color("tan"), np.clip(.35 * patch + .10 * wave, 0, 1))
    back = mix(back, color("cardboardDark"), np.clip(-.45 * patch - .10 * wave, 0, 1))
    crease = np.exp(-(noise(a, b, 2, 8, 22) / .02) ** 2) * step(.1, .5, noise(a, b, 3, 6, 23))
    back = mix(back, color("cardboardDark"), .6 * crease)
    result[:, COLUMNS:] = back
    bump = height.copy()
    bump[:, :COLUMNS] = height[:, first:first + COLUMNS]
    bump[:, COLUMNS:] = .12 * wave - .7 * crease
    save("Autumn_Cutout", result)
    save("Autumn_Cutout_Normal", normals(bump, .9), False)
    meters = HIGH / SIZE
    points = [[round((x - SIZE / 2) * meters, 4), round((y - ring[:, 1].min()) * meters, 4)] for x, y in ring]
    with open(os.path.join(HERE, "cutout.json"), "w", encoding="utf-8", newline="\n") as file:
        json.dump({"about": "The outline of the cardboard Bigfoot in meters, and where its picture is. Made by draw_cutout.py.",
                   "high": HIGH, "first": first, "columns": COLUMNS, "below": float(ring[:, 1].min()) * meters, "outline": points}, file)
    print("OUT corners", len(points), "bounds", ring.min(0), ring.max(0))


main()
