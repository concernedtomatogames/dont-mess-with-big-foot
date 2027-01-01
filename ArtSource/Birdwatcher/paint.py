"""The colors and patterns of the Birdwatcher. Skin, eyes and mouth use the ones of the Adventurer with other colors."""
import math

import numpy as np

import birdwatcher
import textures
from body_template import CHIN
from textures import linear, noise, step

COLORS = {**textures.COLOR, "Skin": "E3BC9B", "Cheek": "D0694A", "Lid": "CF9A78", "Lip": "B56A55", "Nose": "DB8E6C",
          "Silver": "C9C6BE", "Cloud": "C9C6BE", "Brow": "8E8980", "Quilt": "2F7F79", "Check": "E8DCC0", "Collar": "E8DCC0", "Olive": "6B6A3A",
          "Sock": "D9A032", "Boot": "6B3F24", "Sole": "2E2018", "Frame": "6A3216", "Metal": "2B2A2C", "Leather": "3A2418", "Glass": "7FB0B8",
          "Feather": "2F74C0"}
SHARE = {"Silver": .95, "Cloud": 1.15, "Brow": 1.2, "Quilt": 1.05, "Check": 1.0, "Collar": 1.2, "Olive": .7, "Sock": 1.0, "Boot": .9, "Sole": .35, "Eye": 2.3,
         "Frame": 1.1, "Feather": 1.5}
ROUGH = {"Silver": .55, "Cloud": .55, "Brow": .6, "Quilt": .55, "Check": .92, "Collar": .92, "Olive": .88, "Sock": .93, "Boot": .5, "Sole": .8, "Frame": .22,
         "Metal": .35, "Leather": .6, "Glass": .08, "Feather": .6}
SEAM, FIRST = .066, .668        # of the vest, the same as in birdwatcher.py


def pattern(name, d):
    if name not in ROUGH or name == "Sole":
        color, height, rough = textures.pattern(name, d, COLORS)
        return (*aged(color, height, d), rough) if name == "Skin" else (color, height, rough)
    u, v, x, y, z, ao = d.T
    base = np.tile(linear(COLORS[name]), (len(u), 1))
    height, tone, rough = np.zeros(len(u)), np.ones(len(u)), np.full(len(u), ROUGH[name])
    shadow = .40 + .60 * np.clip(ao * 1.12, 0, 1)
    if name in ("Silver", "Brow"):
        w = u + .0022 * noise(u * 45, v * 16) + .0010 * noise(u * 130 + 9, v * 45)
        thick, fine = noise(w * 230, v * 2.2), noise(w * 480 + 31, v * 4)
        groove = np.minimum(np.abs(noise(w * 115 + 7, v * 1.6)) * 4, 1)
        height = .0008 * thick + .0006 * fine + .0014 * groove
        light = np.clip(.60 + .34 * thick + .26 * fine, 0, 1)[:, None]
        dark, bright = ("84827F", "F1EEE6") if name == "Silver" else ("6B675F", "ABA69B")
        base = linear(dark) * (1 - light) + linear(bright) * light
        tone = .66 + .34 * groove
        shadow = .34 + .66 * np.clip(ao * 1.25, 0, 1)
    elif name == "Cloud":
        # The strands of each curl wind around its middle.
        p = np.column_stack([x, y, z - CHIN])
        which, far = np.zeros(len(p), int), np.zeros(len(p))
        for k in range(0, len(p), 20000):
            which[k:k + 20000], far[k:k + 20000] = birdwatcher.nearest_curl(p[k:k + 20000])
        ways = np.array([d for _, d, _ in birdwatcher.CURLS])[which]
        a = np.cross(ways, np.where(np.abs(ways[:, 2:]) < .9, (0, 0, 1.0), (0, 1.0, 0)))
        a /= np.linalg.norm(a, axis=1, keepdims=True)
        b = np.cross(ways, a)
        q = p - birdwatcher.SPOTS[which]
        turn = np.arctan2((q * b).sum(axis=1), (q * a).sum(axis=1)) * np.where(which % 2, 1, -1)
        size = birdwatcher.SIZES[which]
        # No two curls are the same, and none is a perfect spiral.
        loose = .16 * noise(p[:, 0] * 26 + which * 3, p[:, 2] * 26 + p[:, 1] * 20)
        wind = far ** (.80 + .35 * (which * .618 % 1)) * (1.7 + .5 * (which * .381 % 1)) - turn / (2 * math.pi) + which * .37 + loose
        roll = np.abs(wind % 1 - .5) * 2        # 0 in the middle of a turn of the lock, 1 between two
        across = (wind % 1) * size / 2.1 + .0012 * noise(turn * 3 + which * 7, far * 9)
        along = turn * far * size
        thick, fine = noise(across * 330 + which * 5, along * 14 + which), noise(across * 760 + 31, along * 22)
        gap = step(.66, 1.0, roll)
        edge = step(.80, 1.10, far)
        height = .0052 * np.sqrt(np.clip(1 - roll ** 2, 0, 1)) + .0008 * thick + .0005 * fine - .0035 * edge
        light = np.clip(.62 + .30 * thick + .22 * fine, 0, 1)[:, None]
        base = linear("84827F") * (1 - light) + linear("F1EEE6") * light
        tone = (1 - .44 * gap) * (1 - .48 * edge)
        shadow = .40 + .60 * np.clip(ao * 1.2, 0, 1)
    elif name == "Quilt":
        # Seams that pull the cloth in, with small folds next to them, and the zip in front.
        row = (z - FIRST) / SEAM
        near = np.abs(row - np.round(row)) * SEAM
        seam = np.exp(-(near / .0042) ** 2)
        folds = noise(u * 75 + 3 * np.round(row), z * 20) * np.exp(-(near / .017) ** 2)
        thread = (np.abs(((u / .0062) % 1) - .5) < .30) * np.exp(-(near / .0012) ** 2)
        height = -.0045 * seam + .0016 * folds + .0009 * thread + .0004 * noise(u * 300, v * 300)
        tone = (1 - .42 * seam) * (1 + .13 * folds) * (1 + .05 * noise(u * 30, v * 30)) + .25 * thread
        zipper = step(.0085, .0070, np.abs(x)) * (y < -.02)
        teeth = (np.abs(x) < .0030) * (np.abs(((z / .0052) % 1) - .5) < .30)
        height = height * (1 - zipper) + zipper * (.0008 + .0012 * teeth)
        tone = tone * (1 - .45 * zipper) + 1.0 * teeth * zipper
    elif name in ("Check", "Collar"):
        # Flannel: brown and red lines that cross.
        wide = .034
        a = step(.30, .34, np.abs((u / wide) % 1 - .5))
        b = step(.30, .34, np.abs((v / wide) % 1 - .5))
        thin = np.maximum(step(.035, .020, np.abs((u / wide) % 1 - .5)), step(.035, .020, np.abs((v / wide) % 1 - .5)))
        weave = .5 + .25 * np.sin(u / .0016 * math.pi) + .25 * np.sin(v / .0016 * math.pi)
        many = (.52 * (a + b))[:, None]
        base = base * (1 - many) + linear("9A3B2A") * many
        base = base * (1 - .6 * thin[:, None]) + linear("4A3A2C") * .6 * thin[:, None]
        height = .0003 * weave + .0003 * noise(u * 500, v * 500)
        tone = (.88 + .12 * weave) * (1 + .07 * noise(u * 60, v * 60))
        if name == "Check":
            cuff = (np.abs(x) > .33) * step(.800, .795, z)
            height = height - .0012 * np.exp(-((z - .797) / .0018) ** 2) * (np.abs(x) > .33)
            tone = tone * (1 - .10 * cuff)
    elif name == "Olive":
        twill = np.sin((u + v) / .0032 * math.pi)
        height = .0003 * twill + .0012 * noise(u * 14, v * 9) + .0002 * noise(u * 600, v * 600)
        tone = (.94 + .06 * twill) * (1 + .12 * noise(u * 22, v * 12))
        side = np.exp(-((u - math.pi / 2 * .065) / .0016) ** 2)
        height, tone = height - .0009 * side, tone * (1 - .25 * side)
    elif name == "Sock":
        rib = np.abs(np.sin(u / .0115 * math.pi)) ** .7
        yarn = np.abs(np.sin((v + np.abs(((u / .0062) % 1) - .5) * .004) / .0044 * math.pi))
        band = step(.283, .287, z) - step(.346, .350, z)
        height = .0026 * rib + .0009 * yarn
        tone = (.58 + .42 * rib) * (.82 + .18 * yarn) * (1 + .07 * noise(u * 60, v * 60))
        # Two stripes on the fold.
        stripe = ((np.abs(z - .305) < .0042) | (np.abs(z - .322) < .0042)) * band
        base = base * (1 - stripe[:, None]) + linear("F0E3C4") * stripe[:, None]
    elif name == "Boot":
        grain = noise(x * 260 + z * 90, y * 260 + z * 120)
        welt = np.exp(-((z - .019) / .0035) ** 2)
        height = .0004 * grain - .0010 * welt
        tone = (1 + .12 * noise(x * 30, y * 30 + z * 25) + .05 * grain) * (1 - .45 * welt)
        # The laces cross on a tongue in front of the ankle.
        across = np.abs(x) - .0875
        front = step(-.022, -.034, y) * step(.050, .056, z)
        tongue = front * step(.0225, .0205, np.abs(across))
        phase = ((z * .75 - y * .55) / .0150) % 1
        slope = across / .0185 * .5
        lace = np.maximum(step(.17, .11, np.abs((phase - slope) % 1 - .5)), step(.17, .11, np.abs((phase + slope) % 1 - .5))) * step(.0195, .0180, np.abs(across))
        tone = tone * (1 - .35 * tongue)
        base = base * (1 - (lace * front)[:, None]) + linear("D8B36A") * (lace * front)[:, None]
        height = height + .0018 * lace * front
        sole = step(.0165, .0150, z)[:, None]
        base = base * (1 - sole) + linear("3A2A1E") * sole
    elif name == "Frame":
        # Tortoiseshell.
        spot = np.clip(.5 + .9 * noise(x * 75 + 5, z * 75 + y * 60) + .4 * noise(x * 170, z * 170 + y * 90), 0, 1)[:, None]
        base = linear("3A190C") * (1 - spot) + linear("9C4E1E") * spot
    elif name in ("Metal", "Leather"):
        grain = noise(x * 420, z * 420 + y * 300)
        height = (.0005 if name == "Leather" else .0001) * grain
        tone = 1 + .12 * grain + .12 * noise(x * 60, z * 60 + y * 40)
    elif name == "Feather":
        # u goes around the quill and v along it.
        middle = np.abs(x - np.interp(z, [1.522, 1.556, 1.595, 1.640], [.165, .228, .271, .299]))
        barbs = noise(v * 420 + middle * 260, middle * 30)
        height = .0004 * barbs
        tone = 1 + .22 * barbs
        light = step(.0035, .0015, middle)[:, None] * .7
        dark = step(1.606, 1.618, z)[:, None] * .75
        base = base * (1 - dark) + linear("1C2F55") * dark
        base = base * (1 - light) + linear("DCE6EE") * light
    return base * (tone * shadow)[:, None], height, rough


def aged(color, height, d):
    """A few soft lines of a life outdoors: beside the nose, next to the eyes and on the forehead."""
    _, _, x, y, z, _ = d.T
    h, side = z - 1.25, np.abs(x)
    front = step(-.05, -.12, y)
    smile = np.interp(h, [.040, .070, .100, .130, .150], [.076, .081, .074, .056, .042])
    line = .9 * np.exp(-((side - smile) / .0030) ** 2) * step(.040, .065, h) * step(.152, .125, h)
    for k, level in enumerate((.352, .368)):
        line = np.maximum(line, .45 * np.exp(-((h - level + .05 * x * x * 8 - .0015 * noise(x * 40 + k * 9, x * 0)) / .0020) ** 2) * step(.085, .055, side))
    pouch = np.hypot((side - .093) / .040, (h - .205) / .040)
    line = np.maximum(line, .55 * np.exp(-((pouch - 1) / .055) ** 2) * (h < .186))
    line = line * front
    # Corners of the mouth, and the neck.
    neck = np.zeros(len(h))
    for level in (-.030, -.052):
        neck = np.maximum(neck, .5 * np.exp(-((h - level - .012 * np.cos(x * 30)) / .0022) ** 2) * (y < .02))
    line = np.maximum(line, neck)
    return color * (1 - .24 * line[:, None] * np.array([.7, 1.1, 1.2])), height - .0011 * line
