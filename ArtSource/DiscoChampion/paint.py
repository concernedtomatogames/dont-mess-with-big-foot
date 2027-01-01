"""The paint of the Disco Champion: spiral curls, satin with two stripes, the print of his shirt and his medal.

textures.py lays the texture out and bakes it. This file only says what each material looks like.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "Adventurer")]
import body_template as body  # noqa: E402
import champion  # noqa: E402
import textures  # noqa: E402
from textures import TABLE, linear, noise, step  # noqa: E402

COLOR = {"Skin": "8A5536", "Lid": "6A3D27", "Lip": "9A5346", "Nose": "95583A", "Mouth": "34110F", "Tongue": "B5524C", "Teeth": "F4EBD8",
         "Eye": "F3E9D6", "Curl": "2A1B15", "Scalp": "1B110E", "Burn": "2A1B15", "Brow": "2A1B15", "Band": "EBDCBE", "Jacket": "7A45A8",
         "Shirt": "EBDCBE", "Collar": "F3E6C8", "Zip": "A3ADB0", "Ribbon": "C4452F", "Medal": "F0B52E", "Pants": "EBDCBE",
         "Boot": "A86E38", "Sole": "3B2319"}
ROUGH = {"Skin": .58, "Lid": .55, "Lip": .40, "Nose": .48, "Mouth": .35, "Tongue": .30, "Teeth": .25, "Eye": .06, "Curl": .52, "Scalp": .8,
         "Burn": .55, "Brow": .55, "Band": .92, "Jacket": .30, "Shirt": .75, "Collar": .70, "Zip": .32, "Ribbon": .60, "Medal": .22, "Pants": .80,
         "Boot": .42, "Sole": .80}
# Texture space, compared with the real size.
SHARE = {"Curl": .95, "Scalp": .6, "Burn": 1.2, "Brow": 1.3, "Band": 1.1, "Jacket": 1.0, "Shirt": .9, "Collar": .9, "Zip": 1.3, "Ribbon": 1.0,
         "Medal": 2.2, "Pants": .6, "Boot": .7, "Sole": .35, "Eye": 2.3}
DARK, LIGHT = "140C0A", "5A3A29"        # his hair
ORANGE, BROWN, TEAL, CREAM = "E8853D", "6B3A22", "2E8078", "F3E6C8"


def mix(a, b, amount):
    """From one linear color to another."""
    amount = np.asarray(amount)[:, None]
    return a * (1 - amount) + (linear(b) if isinstance(b, str) else b) * amount


def line(x, middle, half, soft=.0006):
    return 1 - step(half - soft, half + soft, np.abs(x - middle))


def skin(x, y, z):
    """Color, tone and roughness of bare skin. Eyelids and lips are painted by distance, so their edges stay soft when they stretch."""
    h = z - body.CHIN
    blotch = noise(x * 28 + 7, z * 28 + y * 20) * .6 + noise(x * 75, z * 75 + y * 60) * .4
    front = step(-.05, -.12, y)
    ax = np.abs(x)
    cheek = np.exp(-(((ax - .100) / .040) ** 2 + ((h - .150) / .036) ** 2)) * front
    ear = step(.162, .176, ax) * step(.085, .11, h) * (1 - step(.215, .24, h))
    warm = np.clip(.50 * cheek + .30 * ear, 0, 1)
    color = mix(np.tile(linear(COLOR["Skin"]), (len(x), 1)), "A04E34", warm)
    shine = np.exp(-((x / .075) ** 2 + ((h - .305) / .022) ** 2)) * front
    color = mix(color, "B07450", .28 * shine)
    # The palms of his hands are lighter.
    arm = body.WRIST - body.ELBOW
    arm = arm / np.linalg.norm(arm)
    back = np.cross([0, -1.0, 0], arm)
    back = back / np.linalg.norm(back) * np.sign(back[2])
    q = np.stack([ax, y, z], 1) - body.WRIST
    palm = step(-.001, -.014, q @ back + .10 * np.maximum(q @ arm - .10, 0)) * step(-.012, .022, q @ arm) * (ax > .3) * (z < .80)
    color = mix(color, "C58E68", .85 * palm)
    lid = np.hypot((ax - .093) / .0345, (h - .217) / .0295)
    color = mix(color, COLOR["Lid"], (1 - step(1.03, 1.26, lid)) * front)
    lip = np.hypot(x / .0500, (h - .050 - .0025 * (x / .045) ** 2) / .0262)
    lip = (1 - step(.96, 1.10, lip)) * front
    color = mix(color, COLOR["Lip"], lip)
    tone = 1 + .05 * blotch
    return color, tone, np.full(len(x), ROUGH["Skin"]) - .16 * lip + .05 * blotch - .08 * shine


def strands(w, along, seed=0.0):
    """Hair combed along one direction, `w` across it: height, and how light it is from 0 to 1."""
    thick, fine = noise(w * 260 + seed, along * 9), noise(w * 620 + 31 + seed, along * 16)
    return .0005 * thick + .0003 * fine, np.clip(.45 + .40 * thick + .28 * fine, 0, 1)


def hair(light):
    return mix(np.tile(linear(DARK), (len(light), 1)), LIGHT, light)


def stripes_on_sleeve(x, y, z):
    """1 on the two cream stripes, which go from the neck to the cuff over the outside of the arm."""
    arm = body.WRIST - body.SHOULDER
    size = np.linalg.norm(arm)
    arm = arm / size
    up = np.cross([0, -1.0, 0], arm)
    up = up * np.sign(up[2])
    q = np.stack([np.abs(x), y, z], 1) - body.SHOULDER
    r = q @ arm
    middle = np.interp(r, [0, .2, .385], [.004, .012, -.008])
    top = (q @ up > 0) * (np.abs(x) > .05) * (z < 1.14)
    return top * line(np.abs(y - middle), .0125, .0062, .0008) * (1 - step(size - .034, size - .030, r)), r, size


def jacket_color(x, y, z):
    """How much of each pixel is satin in the player's color, and not stripe or shirt."""
    stripe, _, _ = stripes_on_sleeve(x, y, z)
    return (1 - stripe) * (1 - inside_opening(x, y, z))


def inside_opening(x, y, z):
    return (y < 0) * step(-.0008, .0008, champion.opening(z) - np.abs(x)) * (z > champion.OPEN_LOW) * (np.abs(x) < .1)


def print_of_shirt(x, z):
    """Rings of the seventies, in rows that alternate."""
    size = .034
    row = np.floor(z / size)
    a = (x / size + .5 * (row % 2)) % 1 - .5
    r = np.hypot(a, (z / size) % 1 - .5) * size
    color = np.tile(linear(CREAM), (len(x), 1))
    color = mix(color, ORANGE, line(r, .0118, .0022, .0005))
    color = mix(color, BROWN, 1 - step(.0052, .0062, r))
    # The first buttons are open.
    return mix(color, COLOR["Skin"], step(-.0006, .0006, .036 * np.clip((z - 1.005) / .095, 0, 1) - np.abs(x)))


def star(u, v, size):
    """1 inside a star with five points."""
    a = (np.arctan2(u, v) + math.pi / 5) % (2 * math.pi / 5) - math.pi / 5
    r = np.hypot(u, v)
    px, py = r * np.cos(a), np.abs(r * np.sin(a))
    tip, notch = np.array([size, 0]), np.array([math.cos(math.pi / 5), math.sin(math.pi / 5)]) * size * .45
    way = notch - tip
    inward = (way[0] * (py - tip[1]) - way[1] * (px - tip[0])) / np.linalg.norm(way)
    return step(-.0005, .0005, inward)


def pattern(name, d):
    """Linear color, height in meters and roughness of one material, for pixels d = (u, v, x, y, z, openness)."""
    u, v, x, y, z, ao = d.T
    count = len(u)
    color = np.tile(linear(COLOR[name]), (count, 1))
    height, tone, rough = np.zeros(count), np.ones(count), np.full(count, ROUGH[name])
    shadow = .42 + .58 * np.clip(ao * 1.12, 0, 1)

    if name in ("Mouth", "Tongue", "Teeth", "Eye"):
        return textures.pattern(name, d, COLOR)
    if name in ("Skin", "Lid", "Lip", "Nose"):
        color, tone, rough = skin(x, y, z)
        height = .00012 * noise(x * 420 + y * 200, z * 420)
        if name == "Nose":
            h = z - body.CHIN
            warm = step(.185, .140, h)
            color = mix(color, COLOR["Nose"], .9 * warm)
            hole = np.exp(-(((np.abs(x) - .020) / .0085) ** 2 + ((h - .1225) / .0055) ** 2))
            tone, rough = tone * (1 - .55 * hole), rough - .08 * warm
    elif name == "Curl":
        # Each coil turns from its middle to its edge.
        r, a = np.hypot(u, v), np.arctan2(v, u)
        seed = noise(np.round(x * 12), np.round(z * 12)) * 9
        turn = r / .0125 - a / (2 * math.pi) + .10 * noise(u * 90 + seed, v * 90)
        round_ = np.abs(np.sin(turn * math.pi))
        bump, light = strands(turn * .0125, a * r * .5, seed)
        height = .0042 * round_ ** .7 + bump
        color = hair(np.clip(light * (.25 + .85 * round_ ** 1.5), 0, 1))
        tone = (.34 + .66 * round_ ** .8) * (1 - .35 * step(.030, .046, r))
        rough = rough + .10 * (1 - round_)
    elif name == "Scalp":
        # Like curls that are out of focus.
        a = np.arctan2(x, -y) * .17
        light = np.clip(.5 + .9 * noise(a * 62, z * 62 + 3) + .4 * noise(a * 150, z * 150), 0, 1)
        color, tone, height = hair(.62 * light), .50 + .50 * light, .0030 * light
    elif name in ("Burn", "Brow"):
        if name == "Burn":      # short and wavy, growing down
            w = u + .0030 * np.sin(v * 230 + noise(u * 50, v * 25) * 4) + .004 * noise(u * 40, v * 30)
            bump, light = strands(w, v)
            wave = np.abs(np.sin(w / .0120 * math.pi)) ** .6
        else:
            w = u + .0012 * noise(u * 60, v * 30)
            bump, light = strands(w, v)
            wave = np.abs(np.sin(w / .0095 * math.pi)) ** .6
        height = .0016 * wave + bump
        color = hair(np.clip(light * (.30 + .70 * wave), 0, 1))
        tone = .55 + .45 * wave
    elif name == "Band":
        # Terry cloth with three stripes.
        color = mix(mix(color, ORANGE, step(.0052, .0060, v)), TEAL, 1 - step(-.0060, -.0052, v))
        loops = np.abs(noise(u * 620, v * 620))
        rib = np.abs(np.sin(u / .0060 * math.pi)) ** .5
        height = .0011 * loops + .0006 * rib
        tone = (.74 + .18 * rib + .16 * loops) * (1 - .30 * np.maximum(line(v, .0056, .0006), line(v, -.0056, .0006)))
    elif name == "Jacket":
        stripe, r, size = stripes_on_sleeve(x, y, z)
        open_ = inside_opening(x, y, z)
        sleeve = np.abs(x) > .2
        ribbed = np.where(sleeve, step(size - .034, size - .030, r), 1 - step(.694, .698, z))
        # Satin: wide, soft folds, deeper where there is air inside.
        loose = np.where(sleeve, step(size - .20, size - .07, r), step(.92, .75, z))
        fold = noise(u * 34 + 2 * noise(u * 12, v * 9), v * 13) + .5 * noise(u * 75 + 5, v * 24 + u * 20)
        gather = noise(u * 55 + noise(u * 20, v * 20), v * 11 + 4) * loose
        height = (.0016 * fold + .0020 * gather) * (1 - ribbed) + ribbed * .0018 * np.abs(np.sin(u / .0068 * math.pi)) ** .7
        sheen = np.clip(.5 + .5 * fold, 0, 1)
        tone = (.80 + .26 * sheen) * (1 - ribbed) + ribbed * (.58 + .34 * np.abs(np.sin(u / .0068 * math.pi)) ** .7)
        tone = tone * (1 - .35 * line(np.where(sleeve, r - (size - .032), z - .696), 0, .0012))
        color = mix(color, CREAM, stripe)
        rough = rough + .45 * ribbed + .08 * stripe - .05 * fold
        # Where it is open there is a shirt, 3 mm deeper.
        color = mix(color, print_of_shirt(x, z), open_)
        tone = tone * (1 - open_) + open_ * (.95 - .30 * step(.008, .0, champion.opening(z) - np.abs(x)))
        height = height * (1 - open_) - .0030 * open_
        rough = rough * (1 - open_) + ROUGH["Shirt"] * open_
    elif name == "Shirt":
        color = print_of_shirt(x, z)
        height = .0002 * noise(u * 700, v * 700)
    elif name == "Collar":
        # u and v are the distances to the front edge and to the outer edge.
        edge = np.minimum(np.abs(u), v)
        color = mix(mix(color, ORANGE, line(edge, .0125, .0034)), BROWN, line(edge, .0195, .0014))
        seam = line(edge, .0045, .0007)
        height = .0002 * noise(x * 700, z * 700) - .0007 * seam
        tone = 1 - .16 * seam + .04 * noise(x * 40, z * 40)
    elif name == "Zip":
        tooth = np.sin(v / .0042 * math.pi + math.pi * (u > 0)) > 0
        middle = line(u, 0, .0030, .0004)
        color = mix(mix(color, "5E686C", 1 - middle), "E4E9E8", middle * tooth)
        height, tone = .0012 * middle * (.4 + .6 * tooth), .75 + .25 * middle * tooth
    elif name == "Ribbon":
        color = mix(color, CREAM, line(u, 0, .0030))
        weave = np.abs(np.sin(v / .0022 * math.pi))
        height, tone = .0003 * weave, .86 + .14 * weave
    elif name == "Medal":
        r = np.hypot(u, v)
        shape = star(u, v + .0006, .0235) * (r < .0268)
        dots = (r > .0268) * (np.cos(np.arctan2(v, u) * 30) > .2) * (r < .0325)
        height = .0016 * shape + .0006 * dots + .00015 * noise(u * 900, v * 900)
        color = mix(mix(color, "C98A1E", (r < .0268) * (1 - shape)), "FFDF7E", np.clip(shape * .75 + dots * .5, 0, 1))
        rough = rough + .18 * (r < .0268) * (1 - shape)
        shadow = .65 + .35 * ao
    elif name == "Pants":
        # Pressed, with a crease in front and a seam at the side.
        leg = np.abs(x) - np.interp(z, [.04, .345, .6], [.115, .080, .070])
        crease = np.exp(-(leg / .0022) ** 2) * (y < 0) * step(.62, .56, z)
        twill = np.sin((x + y + z) / .0032 * math.pi)
        fold = noise((x + y) * 24, z * 7) + .5 * noise((x - y) * 50 + 3, z * 16)
        height = .0011 * crease + .00012 * twill + .0007 * fold
        tone = (.95 + .015 * twill) * (1 + .05 * fold) * (1 + .10 * crease)
        hem = line(z, .058, .0011) * (z < .1)
        height, tone = height - .0006 * hem, tone * (1 - .22 * hem)
    else:   # Boot, Sole
        grain = noise(x * 260 + z * 90, y * 260 + z * 120)
        height, tone = .0003 * grain, 1 + .10 * noise(x * 30, y * 30 + z * 25) + .04 * grain
        if name == "Boot":
            sole = 1 - step(.0190, .0205, z)
            welt = line(z, .0235, .0012)
            toe = line(y + .8 * (z - .03), -.098, .0012)        # the seam of the toe cap
            color = mix(color, COLOR["Sole"], sole)
            height = height - .0009 * toe - .0009 * welt
            tone, rough = tone * (1 - .38 * toe) * (1 - .30 * welt), rough + .35 * sole
    return color * (tone * shadow)[:, None], height, rough


def mask(name, d):
    """White where he wears the color of each player."""
    _, _, x, y, z, _ = d.T
    white = jacket_color(x, y, z) if name == "Jacket" else np.zeros(len(x))
    return np.repeat(white[:, None], 3, axis=1), np.zeros(len(x)), np.ones(len(x))
