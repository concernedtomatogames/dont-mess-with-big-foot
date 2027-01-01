"""The paint of the Explorer: freckles, a scar through one eyebrow, honey-blond hair, and worn outdoor clothes.

textures.py lays the texture out and bakes it. This file only says what each material looks like.
"""
import math

import numpy as np

import body_template as body
import explorer
import textures
from textures import TABLE, linear, noise, step

COLORS = {**textures.COLOR, "Skin": "D0966C", "Cheek": "C76848", "Lid": "B5774F", "Lip": "B85C4A", "Nose": "D38460", "Hair": "D59A3E", "Anorak": "3F74C4",
          "Hood": "3F74C4", "Belt": "6B4226", "Buckle": "D8A440", "Pouch": "7D5230", "Strap": "6B4226", "Rope": "E0622C", "Tee": "F1E7D0", "Cord": "F1E7D0", "Shorts": "9A8452", "Sock": "E9DCC0", "Boot": "B9762F", "Sole": "33261D",
          "Tie": "C4452F", "Eye": "F3E9D6"}
ROUGH = {"Hair": .46, "Anorak": .62, "Hood": .62, "Belt": .5, "Buckle": .28, "Pouch": .6, "Strap": .5, "Rope": .8, "Tee": .9, "Cord": .85, "Shorts": .9, "Sock": .93, "Boot": .6, "Sole": .8, "Tie": .8, "Eye": .06,
         "Skin": .58, "Nose": .5, "Lid": .55, "Lip": .40}
# Texture space, compared with the real size.
SHARE = {"Hair": .8, "Lock": 1.0, "Fringe": 1.25, "Braid": 1.0, "Core": .5, "Tuft": 1.1, "Brow": 1.3, "Anorak": 1.0, "Hood": .9, "Belt": 1.0, "Buckle": 1.2, "Pouch": .9, "Strap": .7, "Rope": .9, "Tee": .9, "Cord": .9,
         "Shorts": .9, "Sock": 1.0, "Boot": .9, "Sole": .35, "Tie": 1.1, "Eye": 2.3}
NAVY, CREAM, PATCH = "2C3E63", "F1E7D0", "8A5A34"


def mix(a, b, amount):
    """From one linear color to another."""
    amount = np.asarray(amount, dtype=float)[:, None]
    return a * (1 - amount) + (linear(b) if isinstance(b, str) else b) * amount


def line(x, middle, half, soft=.0006):
    return 1 - step(half - soft, half + soft, np.abs(x - middle))


def skin(x, y, z):
    """Color, height and roughness of bare skin."""
    h, ax = z - body.CHIN, np.abs(x)
    front = step(-.05, -.12, y) * (h > -.02)
    blotch = noise(x * 28 + 7, z * 28 + y * 20) * .6 + noise(x * 75, z * 75 + y * 60) * .4
    cheek = np.exp(-(((ax - .092) / .040) ** 2 + ((h - .152) / .030) ** 2)) * front
    bridge = np.exp(-((x / .050) ** 2 + ((h - .176) / .026) ** 2)) * front
    knee = np.exp(-(((ax - .080) / .032) ** 2 + ((z - .350) / .034) ** 2)) * (y < -.01)
    hand = step(.86, .74, z) * (ax > .3)
    warm = np.clip(.34 * cheek + .30 * bridge + .34 * knee + .18 * hand, 0, 1)
    color = mix(np.tile(linear(COLORS["Skin"]), (len(x), 1)), COLORS["Cheek"], warm)
    # Freckles, where the sun burns most.
    cell = .0098
    i, j = np.floor(x / cell).astype(int), np.floor(h / cell).astype(int)
    seed, other = TABLE[(i * 7 + 90) % 256, (j * 13 + 40) % 256], TABLE[(i * 5 + 11) % 256, (j * 3 + 77) % 256]
    far = np.hypot(x / cell % 1 - .5 - .36 * other, h / cell % 1 - .5 - .36 * seed) * cell
    many = np.exp(-((ax / .115) ** 4 + ((h - .160) / .034) ** 2)) * step(-.105, -.135, y)
    spots = (seed * .5 + .5 < many * 1.05) * (1 - step(.0009, .0019, far * (1.15 + .35 * other)))
    color = mix(color, "9A5632", .55 * spots)
    # Eyelids with a dark line of lashes that ends in a point, and lips.
    u, v = (ax - body.EYE[0]) / body.EYE_OPEN[0], (h - body.EYE[1]) / body.EYE_OPEN[1]
    eye = np.hypot(u, v)
    color = mix(color, COLORS["Lid"], .9 * (1 - step(1.03, 1.30, eye)) * front)
    up = step(-.10, .25, v)
    lash = up * (1 - step(1.10 + .07 * np.clip(u, 0, 1), 1.16 + .10 * np.clip(u, 0, 1), eye))
    wing = line(v - .62 * (u - 1), .02, .15 * np.clip(1.50 - u, 0, .5) * 2, .03) * (u > .80) * (u < 1.46)
    color = mix(color, "3A2115", np.maximum(lash, wing) * front)
    lip = np.hypot(x / .0485, (h - .050 - .0025 * (x / .045) ** 2) / .0232)
    lip = (1 - step(.97, 1.10, lip)) * front
    color = mix(color, COLORS["Lip"], lip)
    height = .00012 * noise(x * 420 + y * 200, z * 420)
    rough = np.full(len(x), ROUGH["Skin"]) - .17 * lip + .05 * blotch
    tone = 1 + .045 * blotch
    # An old scar that goes through her right eyebrow.
    a, b = x + .1120 + .16 * (h - .300), h - .300
    scar = np.exp(-(a / .0015) ** 2) * (1 - step(.024, .032, np.abs(b))) * front
    color = mix(color, "E9B795", .8 * scar)
    height = height - .0005 * scar
    return color * tone[:, None], height, rough


def strands(u, v, dark, light):
    """Blond hair, lighter where the sun reaches it: color, height and tone."""
    w = u + .0022 * noise(u * 45, v * 16) + .0010 * noise(u * 130 + 9, v * 45)
    thick, fine = noise(w * 230, v * 2.4), noise(w * 500 + 31, v * 4.5)
    groove = np.minimum(np.abs(noise(w * 118 + 7, v * 1.7)) * 4, 1)
    shine = np.clip(.52 + .38 * thick + .28 * fine, 0, 1)
    color = mix(np.tile(linear(dark), (len(u), 1)), light, shine)
    return color, .0008 * thick + .0006 * fine + .0013 * groove, .60 + .40 * groove


def inside_opening(x, y, z):
    return (y < 0) * step(-.0008, .0008, explorer.opening(z) - np.abs(x)) * (z > explorer.OPEN_LOW) * (np.abs(x) < .1)


def stripes(z):
    """Sailor stripes."""
    return line((z / .0165) % 1, .5, .20, .03)


def pockets(x, y, z):
    """Two pockets on the front of the anorak: the whole, its seams and its button."""
    a, b = np.abs(x) - .074, z - .712
    front = y < -.02
    whole = (np.abs(a) < .032) * (np.abs(b) < .034) * front
    rim = np.maximum(line(np.abs(a), .032, .0012) * (np.abs(b) < .035), line(np.abs(b), .034, .0012) * (np.abs(a) < .033))
    rim = np.maximum(rim, line(b, .010 + .008 * np.abs(a) / .032, .0016) * (np.abs(a) < .032)) * front
    return whole, rim, (np.hypot(a, b - .016) < .0042) * front


def elbow(x, y, z):
    """The patch behind each elbow, and its stitches."""
    bone = body.WRIST - body.SHOULDER
    size = np.linalg.norm(bone)
    q = np.stack([np.abs(x), y, z], 1) - body.SHOULDER
    along = q @ (bone / size) - np.linalg.norm(body.ELBOW - body.SHOULDER)
    across = q @ np.cross(bone / size, [0, 1.0, 0])
    far = np.hypot(along / .046, across / .031)
    here = (y > body.ELBOW[1]) * (np.abs(x) > .2)
    return (1 - step(.97, 1.0, far)) * here, line(far, .88, .025, .01) * here * (np.sin(np.arctan2(across / .031, along / .046) * 20) > -.2)


def lining(v):
    """The part of the hood that looks up: its pale inside."""
    return step(.155, .175, v) * (1 - step(.385, .405, v))


def pattern(name, d):
    """Linear color, height in meters and roughness of one material, for pixels d = (u, v, x, y, z, openness)."""
    u, v, x, y, z, ao = d.T
    if name in ("Mouth", "Tongue", "Teeth"):
        return textures.pattern(name, d, COLORS)
    count = len(u)
    shadow = .42 + .58 * np.clip(ao * 1.12, 0, 1)
    if name in ("Skin", "Lid", "Lip", "Nose"):
        color, height, rough = skin(x, y, z)
        if name == "Nose":
            h = z - body.CHIN
            color = mix(color, COLORS["Nose"], .55 * step(.19, .15, h))
            hole = np.exp(-(((np.abs(x) - .0115) / .0052) ** 2 + ((h - .1400) / .0042) ** 2)) * (y < -.16)
            color, rough = color * (1 - .50 * hole)[:, None], rough - .08
        return color * shadow[:, None], height, rough
    if name in ("Hair", "Lock", "Fringe", "Braid", "Core", "Tuft", "Brow"):
        if name == "Hair":      # every strand goes to where the braid starts
            level = z - body.CHIN - .090
            away = np.where(y > .115, x - .130, y - .105)
            u, v = np.arctan2(away, level) * .22, np.hypot(away, level)
        dark, light = ("5E3A18", "96682C") if name == "Brow" else ("8F5A1F", "F2C668")
        color, height, tone = strands(u, v, dark, light)
        if name == "Brow":      # the scar cuts it
            cut = line(x + .1120 + .16 * (z - body.CHIN - .300), 0, .0022)
            color, tone = mix(color, "D9A27C", cut), tone * (1 - cut) + cut
        if name == "Core":      # a braid, painted
            fold = np.abs(np.sin((v / .040 + np.abs((u / .06) % 1 - .5)) * math.pi))
            tone = tone * (.45 + .55 * fold ** .6)
        if name == "Braid":     # dark where a turn goes under the next one
            tone = tone * (1 - .45 * step(.016, .034, np.abs(v)))
        shadow = .34 + .66 * np.clip(ao * 1.25, 0, 1)
        return color * (tone * shadow)[:, None], height, np.full(count, ROUGH["Hair"]) + .08 * (1 - tone)
    color = np.tile(linear(COLORS[name]), (count, 1))
    height, tone, rough = np.zeros(count), np.ones(count), np.full(count, ROUGH[name])
    if name in ("Anorak", "Hood"):
        # Waxed cotton: soft folds and a fine weave.
        fold = noise(x * 26 + y * 18 + 3, z * 15 + y * 9) + .5 * noise(x * 60 + 5, z * 34 + y * 40)
        weave = np.sin(x / .0016 * math.pi) * np.sin(z / .0016 * math.pi)
        height = .0015 * fold + .00008 * weave
        tone = 1 + .09 * fold
    if name == "Anorak":
        size = explorer.man.ARM
        q = np.stack([np.abs(x), y, z], 1) - body.SHOULDER
        r = q @ ((body.WRIST - body.SHOULDER) / size)
        sleeve = np.abs(x) > .2
        cuff = sleeve * step(size - .040, size - .036, r)
        rib = np.abs(np.sin(u / .0068 * math.pi)) ** .7
        height = height * (1 - cuff) + cuff * .0016 * rib
        tone = tone * (1 - cuff) + cuff * (.62 + .34 * rib)
        # Seams: the cuffs, the hem, the yoke, and where the sleeves start.
        seam = np.maximum(line(r, size - .042, .0010) * sleeve, line(z, .662, .0010) * ~sleeve)
        seam = np.maximum(seam, line(z, 1.020, .0010) * (np.abs(x) < .125))
        seam = np.maximum(seam, line(np.abs(x) + .25 * (z - 1.0), .142, .0010) * (z > .93))
        height, tone = height - .0012 * seam, tone * (1 - .32 * seam)
        # Two pockets with flaps below the belt, and leather on the elbows.
        pocket, rim, button = pockets(x, y, z)
        height = height + .0012 * pocket - .0014 * rim + .0010 * button
        tone = tone * (1 - .38 * rim) * (1 + .05 * pocket)
        color = mix(color, "D8A440", button)
        patch, stitch = elbow(x, y, z)
        color = mix(mix(color, PATCH, patch), "E3C083", .8 * stitch)
        height, rough = height + .0010 * patch, rough + .12 * patch
        # Where it is open there is a shirt.
        open_ = inside_opening(x, y, z)
        edge = line(explorer.opening(z) - np.abs(x), -.0045, .0035) * (y < 0) * (z > explorer.OPEN_LOW) * (np.abs(x) < .1)
        below = line(x, 0, .0035) * (y < 0) * (z < explorer.OPEN_LOW + .002) * (z > .865)
        zipper = np.maximum(edge, below)
        teeth = np.sin(z / .0042 * math.pi) > 0
        color = mix(mix(color, "5E686C", zipper), "E4E9E8", zipper * teeth * .8)
        height = height + .0010 * zipper * (.5 + .5 * teeth)
        cloth = mix(np.tile(linear(CREAM), (count, 1)), NAVY, stripes(z))
        color = mix(color, cloth, open_)
        tone = tone * (1 - open_) + open_ * .93
        height = height * (1 - open_) - .0025 * open_
        rough = rough + .25 * open_ - .25 * zipper
    elif name == "Hood":
        inner = lining(v)
        color = mix(color, CREAM, inner)
        rim = np.maximum(line(v, .165, .010, .003), line(v, .395, .010, .003))
        height, tone = height - .0010 * rim, tone * (1 - .28 * rim) * (1 - .18 * inner)
    elif name in ("Belt", "Strap", "Pouch"):
        grain = noise(x * 420, z * 420 + y * 300)
        height = .0004 * grain
        tone = 1 + .10 * grain + .14 * noise(x * 50 + 3, z * 50 + y * 40)
        if name == "Belt":
            edge = np.maximum(line(z, explorer.BELT + .0115, .0008), line(z, explorer.BELT - .0115, .0008)) * (((u / .0060) % 1) < .62)
            color = mix(color, "D8B36A", .75 * edge)
        if name == "Pouch":
            flap = line(z, explorer.BELT - .010, .0013)
            button = np.hypot(np.hypot(x - .1290, y + .0480), z - explorer.BELT + .004) < .005
            height, tone, color = height - .0012 * flap, tone * (1 - .45 * flap), mix(color, "D8A440", button)
    elif name == "Buckle":      # a frame, and the leather in it
        inner = (np.abs(x) < .0150) * (np.abs(z - explorer.BELT) < .0120)
        pin = line(z, explorer.BELT, .0024) * (x > -.016)
        color = mix(color, COLORS["Belt"], inner * (1 - pin))
        height, rough = -.0020 * inner * (1 - pin), rough + .25 * inner * (1 - pin)
        tone = 1 + .10 * noise(x * 90, z * 90)
    elif name == "Rope":        # two strands turn around each other, one with dark marks
        turn = (v + u * .9) / .0150
        ridge = np.abs(np.sin(turn * math.pi))
        height, tone = .0010 * ridge, .60 + .40 * ridge ** .7
        color = mix(color, CREAM, (np.floor(turn) % 4 == 0) * .85)
    elif name == "Tee":
        color = mix(color, NAVY, stripes(z))
        color = mix(color, NAVY, step(1.139, 1.1405, z))
        height = .0002 * noise(u * 700, v * 700)
    elif name == "Cord":
        twist = np.abs(np.sin((v + u) / .0044 * math.pi))
        height, tone = .0006 * twist, .76 + .24 * twist
    elif name == "Shorts":
        twill = np.sin((x + y + z) / .0032 * math.pi)
        wear = noise(x * 30, z * 24 + y * 20)
        height = .0002 * twill + .0009 * noise(x * 26 + y * 18, z * 20)
        tone = (.96 + .03 * twill) * (1 + .11 * wear)
        side = np.abs(x) > .085
        fold = line(z, .4835, .0016)
        # Pockets on the sides, with a flap and a button.
        a, b = y - .004, z - .545
        box = (np.abs(a) < .036) * (np.abs(b) < .034) * side
        rim = np.maximum(line(np.abs(a), .036, .0012) * (np.abs(b) < .035), line(np.abs(b), .034, .0012) * (np.abs(a) < .037)) * side
        flap = line(b, .014 - .006 * (1 - np.abs(a) / .036), .0014) * (np.abs(a) < .036) * side
        button = (np.hypot(a, b - .014) < .0042) * side
        height = height + .0010 * box - .0012 * np.maximum(np.maximum(rim, flap), fold) + .0010 * button
        tone = tone * (1 - .34 * np.maximum(np.maximum(rim, flap), fold)) * (1 + .05 * box)
        color = mix(color, "4A3420", button)
    elif name == "Sock":
        rib = np.abs(np.sin(u / .0115 * math.pi)) ** .7
        yarn = np.abs(np.sin((v + np.abs(((u / .0062) % 1) - .5) * .004) / .0044 * math.pi))
        height = .0026 * rib + .0009 * yarn
        tone = (.62 + .38 * rib) * (.84 + .16 * yarn) * (1 + .06 * noise(u * 60, v * 60))
        color = mix(color, "C4452F", line(z, .2315, .0042))
        color = mix(color, "2E8078", line(z, .2185, .0034))
        fleck = TABLE[np.floor(u / .0031).astype(int) % 256, np.floor(v / .0044).astype(int) % 256] > .90
        color = mix(color, "8A7454", .7 * fleck)
    elif name == "Tie":
        height, tone = .0006 * np.abs(np.sin(z / .003 * math.pi)), .9 + .1 * noise(x * 300, z * 300)
    elif name == "Boot":
        grain = noise(x * 260 + z * 90, y * 260 + z * 120)
        height = .0005 * grain
        tone = (1 + .13 * noise(x * 30, y * 30 + z * 25) + .05 * grain)
        across = np.abs(x) - .0875
        # A padded collar, a cap on the toes, a tongue with red laces, and a sole with teeth.
        pad = step(.108, .111, z)
        color = mix(color, "5A3A22", pad)
        toe = line(y + .9 * (z - .03), -.112, .0013)
        scuff = step(-.12, -.165, y) * (.5 + .5 * noise(x * 90, z * 90))
        color = mix(color, "DDA868", .45 * scuff * (1 - pad))
        front = step(-.022, -.034, y) * step(.054, .060, z)
        tongue = front * step(.0240, .0220, np.abs(across))
        phase = ((z * .75 - y * .55) / .0165) % 1
        slope = across / .0200 * .5
        lace = np.maximum(step(.20, .13, np.abs((phase - slope) % 1 - .5)), step(.20, .13, np.abs((phase + slope) % 1 - .5))) * step(.0210, .0195, np.abs(across)) * front
        color = mix(mix(color, "5A3A22", .7 * tongue), "CF3F2C", lace)
        sole = step(.0235, .0220, z)
        lugs = (np.sin((y + np.abs(x) * .3) / .0105 * math.pi) > .25) * (z < .011)
        color = mix(color, COLORS["Sole"], sole)
        welt = line(z, .0262, .0014)
        color = mix(color, "E3C083", .8 * welt * (((y / .0060) % 1) < .62))
        height = height - .0010 * toe + .0019 * lace - .0018 * lugs - .0006 * np.exp(-((z - .109) / .0016) ** 2)
        tone = tone * (1 - .36 * toe) * (1 - .30 * lugs)
        rough = rough + .25 * sole
    elif name == "Eye":
        r = np.hypot(u, v)
        ring = np.arctan2(v, u)
        iris = (1 - step(.0212, .0220, r)) * (y < -.05)
        rays = .5 + .5 * noise(ring * 9 + 50, r * 60)
        green = mix(np.tile(linear("4A4A22"), (count, 1)), "9A8A3E", np.clip(rays * step(.0210, .0155, r), 0, 1))
        green = green * (1 - .75 * step(.0178, .0216, r))[:, None]
        green = mix(green, "0B0706", 1 - step(.0128, .0144, r))
        color = mix(color, green, iris)
        shadow = .72 + .28 * np.clip(ao * 1.15, 0, 1)
    return color * (tone * shadow)[:, None], height, rough


def mask(name, d):
    """White where she wears the color of each player."""
    _, v, x, y, z, _ = d.T
    white = np.zeros(len(x))
    if name == "Anorak":
        zipper = np.maximum(line(explorer.opening(z) - np.abs(x), -.0045, .0035) * (z > explorer.OPEN_LOW), line(x, 0, .0035) * (z < explorer.OPEN_LOW + .002) * (z > .865))
        white = (1 - inside_opening(x, y, z)) * (1 - zipper * (y < 0) * (np.abs(x) < .1)) * (1 - elbow(x, y, z)[0]) * (1 - pockets(x, y, z)[2])
    elif name == "Hood":
        white = 1 - lining(v)
    return np.repeat(white[:, None], 3, axis=1), np.zeros(len(x)), np.ones(len(x))
