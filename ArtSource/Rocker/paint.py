"""The paint of the Rocker: golden hair with every strand in its place, fair skin, a varsity jacket and blue jeans.

textures.py lays the texture out and bakes it. This file only says what each material looks like.
"""
import math

import numpy as np

import rocker  # It knows where the other modules are.
import body_template as body
import champion
import paint_kit as kit
import textures
from paint_kit import flat, line, mix
from textures import linear, noise, step

COLORS = {**textures.COLOR, "Skin": "F2BA90", "Cheek": "D9765A", "Freckle": "B97A54", "Lid": "D8946C", "Lip": "C07460", "Nose": "E69470", "Jacket": "3F74C4",
          "Collar": "3F74C4", "Tee": "F4EFE2", "Jeans": "2F4870", "Cuff": "A9BCD0", "Sock": "F4EFE2", "Shoe": "2A2426", "Sole": "E9DFC8", "Eye": "F6EEE0"}
ROUGH = {"Jacket": .84, "Collar": .92, "Tee": .88, "Jeans": .86, "Cuff": .88, "Sock": .93, "Shoe": .28, "Sole": .6, "Eye": .06}
HAIR = ("Hair", "Lock", "Quiff", "Curl", "Brow")
DARK, LIGHT = "A8752A", "FBDF8C"
# Texture space, compared with the real size.
SHARE = {"Hair": .6, "Lock": .9, "Quiff": 1.0, "Curl": 1.3, "Brow": 1.3, "Jacket": 1.0, "Collar": 1.0, "Tee": .8, "Jeans": .8, "Cuff": .8, "Sock": .6, "Shoe": .9, "Sole": .35, "Eye": 2.3}
CREAM, THREAD, WHITE = "F3E6C8", "E3A94A", "F4EFE2"
WAIST = .722        # where the ribs of the jacket start


def on_sleeve(x, z):
    """The sleeves are of leather: how far inside of one a point is, in meters."""
    return np.where(np.abs(x) > .19, .05, np.where(z > .925, np.abs(x) + .25 * (z - 1.0) - .150, -.05))


def reach(x, y, z):
    size = np.linalg.norm(body.WRIST - body.SHOULDER)
    return (np.stack([np.abs(x), y, z], 1) - body.SHOULDER) @ ((body.WRIST - body.SHOULDER) / size) - size


def inside_opening(x, y, z):
    return (y < 0) * step(-.0008, .0008, champion.opening(z) - np.abs(x)) * (z > champion.OPEN_LOW) * (np.abs(x) < .1)


def letter(x, y, z):
    """A big B on the left of his chest, for the school, or for Bigfoot: the whole patch and its inner part."""
    a, b = x - .078, z - .905
    half, high = .0190, .0290
    outer = np.full(len(x), 1.0)
    for middle, r in ((.0140, .0150), (-.0135, .0160)):     # the two bellies
        q = np.hypot(np.maximum(a - (half - r), 0), b - middle) - r
        belly = np.where(a > half - r, q, np.abs(b - middle) - r)
        outer = np.minimum(outer, np.maximum(belly, -(a + half)))
    stem = np.maximum(np.abs(a + half - .0060) - .0060, np.abs(b) - high)
    outer = np.minimum(outer, stem)
    for middle, r in ((.0140, .0052), (-.0135, .0062)):
        hole = np.maximum(np.abs(b - middle) - r, np.abs(a - .0010) - .0085)
        outer = np.maximum(outer, -hole)
    front = y < -.02
    return (1 - step(.0022, .0032, outer)) * front, (1 - step(-.0006, .0004, outer)) * front


def stripes(t):
    """Two cream lines on ribbed cloth. t goes from one edge to the other."""
    return np.maximum(line(t, .32, .075, .02), line(t, .68, .075, .02))


def knitted(x, y, z):
    """How much a point of the jacket is on its ribs, and how far across them it is."""
    r = reach(x, y, z)
    cuff = (np.abs(x) > .2) * step(-.0420, -.0400, r)
    waist = (np.abs(x) < .2) * step(WAIST, WAIST - .002, z)
    return np.maximum(cuff, waist), np.where(np.abs(x) > .2, (r + .041) / .050, (WAIST - z) / .062)


def front_edge(x, y, z):
    """The placket: its stitches and its buttons."""
    near = (y < 0) * (np.abs(x) < .1)
    low = near * (z < champion.OPEN_LOW + .002) * (z > WAIST)
    button = low * (1 - step(.0050, .0058, np.hypot(x, (z - .745) % .052 - .026)))
    return low * line(x, 0, .0010), low * line(np.abs(x), .0125, .0006) * kit.stitches(z), button


def pattern(name, d):
    """Linear color, height in meters and roughness of one material, for pixels d = (u, v, x, y, z, openness)."""
    u, v, x, y, z, ao = d.T
    if name in ("Mouth", "Tongue", "Teeth"):
        return textures.pattern(name, d, COLORS)
    count = len(u)
    shadow = .42 + .58 * np.clip(ao * 1.12, 0, 1)
    if name in ("Skin", "Lid", "Lip", "Nose"):
        color, height, rough = kit.skin(x, y, z, COLORS, blush=.50, freckles=.45, lip=(.0480, .0205), ears=True)
        if name == "Nose":
            color, rough = kit.nose(color, x, y, z, COLORS["Nose"], (.0130, .1340)), rough - .06
        h = z - body.CHIN
        # A dimple in his chin.
        dimple = np.exp(-((x / .0034) ** 2 + ((h - .012) / .0095) ** 2)) * (y < -.08)
        color, height = color * (1 - .24 * dimple)[:, None], height - .0012 * dimple
        return color * (.50 + .50 * np.clip(ao * 1.12, 0, 1))[:, None], height, rough
    if name in HAIR:
        if name == "Hair":      # up in front, and back at the sides
            u, v = np.arctan2(np.abs(x), z - body.CHIN - .22) * .2, y
        dark, light = ("6E4C22", "B5873F") if name == "Brow" else (DARK, LIGHT)
        color, height, tone = kit.strands(u, v, dark, light, .56)
        # The pomade shines, and below it is darker.
        # Not under the big wave, which would look like a slit from the side.
        least = .80 if name == "Quiff" else .46
        shade = least + (1 - least) * np.clip(ao * 1.25, 0, 1)
        return color * (tone * shade)[:, None], height, .36 + .10 * (1 - tone)
    color = flat(COLORS[name], count)
    height, tone, rough = np.zeros(count), np.ones(count), np.full(count, ROUGH[name])
    if name == "Jacket":
        ribs, across = knitted(x, y, z)
        sleeve = step(-.0006, .0006, on_sleeve(x, z)) * (1 - ribs)
        # Boiled wool, and leather on the sleeves.
        fold = noise(x * 26 + y * 18 + 3, z * 15 + y * 9) + .5 * noise(x * 60 + 5, z * 34 + y * 40)
        felt, grain = noise(x * 700, z * 700 + y * 500), noise(x * 420 + y * 200, z * 420)
        height = .0012 * fold + .00020 * felt * (1 - sleeve) + .00030 * grain * sleeve
        tone = 1 + .07 * fold + .05 * felt * (1 - sleeve)
        color, rough = mix(color, CREAM, sleeve), rough - .40 * sleeve
        high, dark = kit.rib(u, v, .0068)
        height, tone = height * (1 - ribs) + high * ribs, tone * (1 - ribs) + dark * ribs
        color = mix(color, CREAM, ribs * stripes(across))
        seam = np.maximum(line(on_sleeve(x, z), 0, .0012), line(ribs, .5, .3, .1))
        # Two slanted pockets with leather edges.
        a, b = np.abs(x) - .085, z - .790
        slit = (np.abs(a - .30 * b) < .0052) * (np.abs(b) < .034) * (y < -.01)
        placket, stitch, button = front_edge(x, y, z)
        color = mix(mix(color, CREAM, np.maximum(slit, button)), "2A2426", .35 * stitch)
        seam = np.maximum(np.maximum(seam, placket), line(a - .30 * b, 0, .0010) * slit)
        patch, inner = letter(x, y, z)
        color = mix(mix(color, CREAM, patch), "C4452F", inner)
        height = height - .0012 * seam + .0012 * patch + .0006 * inner + .0014 * button
        tone = tone * (1 - .34 * seam)
        open_ = inside_opening(x, y, z)
        color = mix(color, COLORS["Tee"], open_)
        height, tone, rough = height * (1 - open_) - .0025 * open_, tone * (1 - open_) + .96 * open_, rough * (1 - open_) + .88 * open_
        edge = line(champion.opening(z) - np.abs(x), -.0030, .0022) * (y < 0) * (z > champion.OPEN_LOW) * (np.abs(x) < .1)
        color, tone = mix(color, CREAM, edge), tone * (1 - .10 * edge)
    elif name == "Collar":
        height, tone = kit.rib(u, v, .0068)
        color = mix(color, CREAM, stripes((v - .004) / .050))
    elif name == "Tee":
        high, dark = kit.rib(u, v, .0050)
        band = step(1.136, 1.1375, z)
        height, tone = .4 * high * band, 1 - band * (1 - dark) * .5
    elif name == "Jeans":
        height, tone = kit.denim(x, y, z)
        knee = np.exp(-(((np.abs(x) - .080) / .032) ** 2 + ((z - .345) / .052) ** 2)) * (y < -.01)
        thigh = np.exp(-(((np.abs(x) - .075) / .030) ** 2 + ((z - .520) / .080) ** 2)) * (y < -.01)
        color = mix(color, "7E9CC4", .42 * knee + .30 * thigh)
        side = line(y, .004, .0009) * (np.abs(x) > .075)
        thread = (line(y, .0085, .0006) * (np.abs(x) > .075) + line(y, -.0005, .0006) * (np.abs(x) > .075)) * kit.stitches(z)
        height, tone = height - .0012 * side, tone * (1 - .36 * side)
        color = mix(color, THREAD, .9 * np.clip(thread, 0, 1))
    elif name == "Cuff":
        height, tone = kit.denim(x, y, z)
        color = mix(color, THREAD, .8 * line(z, .155, .0007) * kit.stitches(u))
    elif name == "Sock":
        height, tone = kit.rib(u, v)
    elif name == "Shoe":        # black in front and behind, and white in the middle
        across = np.abs(x) - .0875
        saddle = step(-.118 + .12 * (z - .03), -.114 + .12 * (z - .03), y) * (1 - step(.022, .026, y))
        front = step(-.030, -.042, y) * step(.044, .050, z) * saddle
        phase = ((z * .75 - y * .55) / .0165) % 1
        lace = step(.18, .11, np.abs(phase - .5)) * step(.0210, .0195, np.abs(across)) * front
        color = mix(mix(color, WHITE, saddle), "2A2426", lace)
        edge = np.maximum(line(y, -.116 + .12 * (z - .03), .0010), line(y, .024, .0010))
        welt = step(.0235, .0220, z)
        color = mix(color, COLORS["Sole"], welt)
        height, tone = .0012 * lace + .0012 * saddle - .0008 * edge, (1 + .06 * noise(x * 40, y * 40 + z * 30)) * (1 - .25 * line(z, .0235, .0010))
        rough = rough + .22 * saddle + .25 * welt
    elif name == "Sole":
        tone = .80 + .20 * (np.sin((y + np.abs(x) * .3) / .009 * math.pi) > 0)
    elif name == "Eye":
        color = kit.eye(u, v, y, COLORS["Eye"], "2E5E58", "8CC4A4")
        shadow = .72 + .28 * np.clip(ao * 1.15, 0, 1)
    return color * (tone * shadow)[:, None], height, rough


def mask(name, d):
    """White where he wears the color of each player."""
    _, v, x, y, z, _ = d.T
    white = np.zeros(len(x))
    if name == "Jacket":
        ribs, across = knitted(x, y, z)
        white = (1 - step(-.0006, .0006, on_sleeve(x, z)) * (1 - ribs)) * (1 - ribs * stripes(across)) * (1 - inside_opening(x, y, z))
        a, b = np.abs(x) - .085, z - .790
        white = white * (1 - (np.abs(a - .30 * b) < .0052) * (np.abs(b) < .034) * (y < -.01)) * (1 - front_edge(x, y, z)[2]) * (1 - letter(x, y, z)[0])
        white = white * (1 - line(champion.opening(z) - np.abs(x), -.0030, .0022) * (y < 0) * (z > champion.OPEN_LOW) * (np.abs(x) < .1))
    elif name == "Collar":
        white = 1 - stripes((v - .004) / .050)
    return np.repeat(white[:, None], 3, axis=1), np.zeros(len(x)), np.ones(len(x))
