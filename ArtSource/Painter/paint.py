"""The paint of the Painter: very fair skin, dark brown waves, cream wool, and dungarees with all the colors that she has used.

textures.py lays the texture out and bakes it. This file only says what each material looks like.
"""
import math

import numpy as np

import body_template as body
import paint_kit as kit
import painter
import textures
from paint_kit import flat, line, mix
from textures import linear, noise, step

COLORS = {**textures.COLOR, "Skin": "FACDB2", "Cheek": "E87660", "Freckle": "B98468", "Lid": "E2A48A", "Lash": "2A1A14", "Lip": "C4625A", "Nose": "F0A084",
          "Hair": "3A2218", "Knit": "F0E4CC", "Denim": "3F74C4", "Cuff": "C9D6E2", "Sock": "D9A032", "Shoe": "C4452F", "Sole": "E9DFC8", "Button": "D8A440",
          "Handle": "D8A440", "Metal": "A3ADB0", "Bristle": "2E8078", "Loop": "3F74C4", "Eye": "F6EEE0"}
ROUGH = {"Knit": .94, "Neck": .94, "Denim": .86, "Bib": .86, "Strap": .86, "Loop": .86, "Cuff": .88, "Sock": .93, "Shoe": .85, "Sole": .6, "Button": .28, "Handle": .4,
         "Metal": .3, "Bristle": .35, "Eye": .06}
HAIR = ("Hair", "Under", "Lock", "Fringe", "Brow")
DARK, LIGHT = "21120C", "7A4C32"
# Texture space, compared with the real size.
SHARE = {"Hair": .6, "Under": .5, "Lock": .85, "Fringe": 1.15, "Brow": 1.3, "Knit": 1.0, "Neck": 1.0, "Denim": .9, "Bib": 1.2, "Strap": .9, "Cuff": .8, "Sock": .7, "Shoe": .9,
         "Sole": .35, "Button": 1.2, "Handle": .8, "Metal": .8, "Bristle": 1.0, "Loop": .8, "Eye": 2.3}
RUBBER, THREAD = "F3E9D6", "E3B45A"

# Where she wiped her brushes or her hands: x, y (None for only in front), z, size, and the color.
SPLASHES = ((.100, -.07, .520, .026, "2E8078"), (.066, -.07, .585, .017, "F0B52E"), (-.072, -.07, .455, .024, "E8853D"), (-.110, -.06, .600, .019, "F3E6C8"),
            (.120, -.03, .395, .018, "C4452F"), (-.060, -.07, .330, .017, "2F74C0"), (.085, -.06, .300, .014, "6FA83A"), (.030, -.11, .905, .015, "E8853D"),
            (-.046, -.11, .950, .011, "F0B52E"), (-.095, .09, .560, .030, "2E8078"), (.088, .10, .610, .022, "F0B52E"), (-.118, -.01, .705, .015, "C4452F"))


def splash(x, y, z):
    """Uneven spots with some drops around them: a color for each point and how much of it."""
    count = len(x)
    color, amount = np.zeros((count, 3)), np.zeros(count)
    for n, (a, b, c, size, paint) in enumerate(SPLASHES):
        u, v = x - a, z - c
        near = (np.abs(y - b) < .075) * (np.hypot(u, v) < size * 2.6)
        turn = np.arctan2(v, u)
        edge = size * (.70 + .11 * np.sin(turn * 2 + n * 1.3) + .13 * np.sin(turn * 3 + n * 2.9) + .07 * np.sin(turn * 7 + n * 2.1))
        here = 1 - step(-.0008, .0008, np.hypot(u, v) - edge)
        for k in range(4):
            angle, far = n * 1.7 + k * 1.9, size * (1.35 + .25 * (k % 3))
            here = np.maximum(here, 1 - step(-.0006, .0006, np.hypot(u - math.cos(angle) * far, v - math.sin(angle) * far) - size * (.10 + .05 * (k % 3))))
        here = here * near
        color = color * (1 - here)[:, None] + linear(paint) * here[:, None]
        amount = np.maximum(amount, here)
    return color / np.maximum(amount, 1e-6)[:, None], amount


def pocket(x, z):
    """The one on the bib: the whole of it, its edge and its seams."""
    b = z - .905
    low = np.maximum(np.abs(x) - (.044 - .010 * step(-.020, -.040, b)), np.abs(b + .004) - .036)
    return low < 0, line(low, -.0015, .0010), line(low, -.0055, .0006) + line(x, .018, .0008) * (low < 0)


def pattern(name, d):
    """Linear color, height in meters and roughness of one material, for pixels d = (u, v, x, y, z, openness)."""
    u, v, x, y, z, ao = d.T
    if name in ("Mouth", "Tongue", "Teeth"):
        return textures.pattern(name, d, COLORS)
    count = len(u)
    shadow = .42 + .58 * np.clip(ao * 1.12, 0, 1)
    if name in ("Skin", "Lid", "Lip", "Nose"):
        color, height, rough = kit.skin(x, y, z, COLORS, blush=.72, freckles=.22, lashes=1.0, lip=(.0490, .0240))
        if name == "Nose":
            color, rough = kit.nose(color, x, y, z, COLORS["Nose"]), rough - .06
        h = z - body.CHIN
        # A beauty mark under her left eye, and a little paint on her right cheek and her fingers.
        color = mix(color, "5A3426", 1 - step(.0020, .0030, np.hypot(x - .066, h - .128) + (y > 0)))
        a, b = (x + .106) * .94 + (h - .124) * .34, (h - .124) * .94 - (x + .106) * .34
        smear = np.hypot(a / .024, b / .0085) + .22 * noise(b * 700, a * 45) + (y > 0)
        color = mix(color, "2E8078", .90 * (1 - step(.84, .96, smear)))
        finger = (np.abs(x) > .3) * step(.668, .655, z + .012 * noise(x * 90, y * 90)) * (noise(x * 60 + 3, y * 60) > .05)
        color = mix(color, np.where((x > 0)[:, None], linear("F0B52E"), linear("2F74C0")), .8 * finger)
        return color * (.52 + .48 * np.clip(ao * 1.12, 0, 1))[:, None], height, rough
    if name in HAIR:
        if name == "Hair":
            # From the parting to the sides.
            u, v = y, np.arctan2(np.abs(x - painter.PART_X), z - body.CHIN - .20) * .2
        color, height, tone = kit.strands(u, v, DARK, LIGHT, .40 if name != "Brow" else .25)
        if name == "Under":
            tone = tone * .62
        shade = .34 + .66 * np.clip(ao * 1.25, 0, 1)
        # Not shiny: on hair this dark, the sky would draw a pale line around every lock.
        return color * (tone * shade)[:, None], height, .72 + .10 * (1 - tone)
    color = flat(COLORS.get(name, COLORS["Denim"]), count)
    height, tone, rough = np.zeros(count), np.ones(count), np.full(count, ROUGH[name])
    if name == "Knit":
        size = painter.man.ARM
        q = np.stack([np.abs(x), y, z], 1) - body.SHOULDER
        r = q @ ((body.WRIST - body.SHOULDER) / size)
        cuff = (np.abs(x) > .2) * step(size - .044, size - .040, r)
        height, tone = kit.knit(u, v)
        high, dark = kit.rib(u, v, .0090)
        height, tone = height * (1 - cuff) + high * cuff, tone * (1 - cuff) + dark * cuff
        tone = tone * (1 + .05 * noise(x * 40, z * 40 + y * 30))
        # Two thin stripes above each cuff.
        for at, paint in ((size - .066, "2E8078"), (size - .082, "E8853D")):
            color = mix(color, paint, line(r, at, .0050) * (np.abs(x) > .2))
    elif name == "Neck":
        color = flat(COLORS["Knit"], count)
        height, tone = kit.rib(u, v, .0100)
    elif name in ("Denim", "Bib", "Strap", "Loop"):
        color = flat(COLORS["Denim"], count)
        height, tone = kit.denim(x, y, z)
        seam, thread = np.zeros(count), np.zeros(count)
        if name == "Denim":
            waist = z > painter.WAIST - .030
            side = line(y, .006, .0009) * (np.abs(x) > .075) * ~waist
            middle = line(x, 0, .0009) * (z > .58) * ~waist
            seam = np.maximum(np.maximum(side, middle), line(z, painter.WAIST - .030, .0010))
            thread = np.maximum(line(y, .0105, .0006) * (np.abs(x) > .075) * kit.stitches(z) * ~waist, line(z, painter.WAIST - .035, .0006) * kit.stitches(u))
            # Pockets in front, and two patches of denim behind.
            a, b = np.abs(x), z - .745
            edge = (y < -.01) * line(np.hypot((a - .150) / .085, (b - .030) / .070), 1, .014, .010) * (b < .045) * (a < .135)
            seam, thread = np.maximum(seam, edge), np.maximum(thread, (y < -.01) * line(np.hypot((a - .150) / .085, (b - .030) / .070), 1.09, .010, .006) * (b < .045) * (a < .135) * kit.stitches(z + a))
            box = np.maximum(np.abs(a - .066) - .036, np.abs(z - .655) - .038 + .25 * np.abs(a - .066)) + (y < .03)
            seam, thread = np.maximum(seam, line(box, 0, .0010)), np.maximum(thread, line(box, -.0045, .0006) * kit.stitches(a + z))
            knee = np.exp(-(((a - .085) / .034) ** 2 + ((z - .350) / .050) ** 2)) * (y < -.01)
            color = mix(color, "FFFFFF", .16 * knee)
        elif name == "Bib":
            whole, edge, sewn = pocket(x, z)
            height = height + .0010 * whole
            seam, thread = np.maximum(edge, line(z, painter.BIB - .012, .0007)), sewn * kit.stitches(x + z)
            half = np.interp(z, [painter.WAIST, .88, painter.BIB], [.100, .082, .070])
            thread = np.maximum(thread, line(np.abs(x), half - .006, .0006) * kit.stitches(z))
        elif name == "Strap":
            thread = line(np.abs(u), .0085, .0006) * kit.stitches(v)
        height, tone = height - .0012 * seam, tone * (1 - .36 * seam)
        color = mix(color, THREAD, .85 * np.clip(thread, 0, 1))
        if name != "Loop":
            wet, amount = splash(x, y, z)
            color, height, rough = mix(color, wet, amount), height + .0007 * amount, rough - .28 * amount
            tone = tone * (1 - amount) + amount
    elif name == "Cuff":
        height, tone = kit.denim(x, y, z)
        color = mix(color, THREAD, .8 * line(z, .196, .0007) * kit.stitches(u))
    elif name == "Sock":
        height, tone = kit.rib(u, v)
    elif name == "Shoe":
        weave = np.sin(x / .0016 * math.pi) * np.sin((z + y) / .0016 * math.pi)
        height, tone = .0001 * weave, 1 + .05 * weave + .08 * noise(x * 40, y * 40 + z * 30)
        across = np.abs(x) - .0875
        front = step(-.020, -.032, y) * step(.050, .056, z) * (y > -.122)
        tongue = front * step(.0230, .0210, np.abs(across))
        phase, slope = ((z * .75 - y * .55) / .0165) % 1, across / .0200 * .5
        lace = np.maximum(step(.20, .13, np.abs((phase - slope) % 1 - .5)), step(.20, .13, np.abs((phase + slope) % 1 - .5))) * step(.0200, .0185, np.abs(across)) * front
        cap = step(-.120, -.123, y)
        rubber = np.maximum(step(.0300, .0285, z), cap)
        color = mix(mix(color, "F3E9D6", .25 * tongue), RUBBER, np.maximum(lace, rubber))
        color = mix(color, "2C3E63", line(z, .0215, .0018) * (1 - cap))
        height, rough = height + .0016 * lace + .0010 * rubber, rough - .30 * rubber
        edge = np.maximum(line(z, .0302, .0009) * (1 - cap), line(y, -.1205, .0009) * (z > .03))
        tone = tone * (1 - .30 * edge) * (1 - rubber * .06 * (1 + noise(x * 60, y * 60)))
        drop = (1 - step(.0030, .0038, np.hypot(x - .094, y + .145))) + (1 - step(.0042, .0050, np.hypot(x + .080, y + .138)))
        color = mix(color, "2F74C0", np.clip(drop, 0, 1) * (z > .02))
    elif name == "Sole":
        tone = .80 + .20 * (np.sin((y + np.abs(x) * .3) / .009 * math.pi) > 0)
    elif name == "Metal":
        tone = 1 - .3 * (np.sin(z / .004 * math.pi) > .6)
    elif name == "Bristle":
        height, tone = .0004 * noise(x * 900, y * 900), .85 + .15 * noise(x * 700, y * 700 + z * 40)
    elif name == "Eye":
        color = kit.eye(u, v, y, COLORS["Eye"], "4A2614", "A8683A")
        shadow = .72 + .28 * np.clip(ao * 1.15, 0, 1)
    return color * (tone * shadow)[:, None], height, rough


def mask(name, d):
    """White where she wears the color of each player."""
    _, _, x, y, z, _ = d.T
    white = np.zeros(len(x))
    if name in ("Denim", "Bib", "Strap"):
        white = 1 - splash(x, y, z)[1]
    elif name == "Loop":
        white = np.ones(len(x))
    return np.repeat(white[:, None], 3, axis=1), np.zeros(len(x)), np.ones(len(x))
