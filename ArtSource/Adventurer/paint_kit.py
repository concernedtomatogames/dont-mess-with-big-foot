"""What the paint of several characters has in common: skin, eyes, strands of hair and some kinds of cloth.

Points are numpy arrays in meters, colors are linear, and heights are for the normal map.
"""
import math

import numpy as np

import body_template as body
from textures import TABLE, linear, noise, step


def mix(a, b, amount):
    """From one linear color to another."""
    amount = np.asarray(amount, dtype=float)[:, None]
    return a * (1 - amount) + (linear(b) if isinstance(b, str) else b) * amount


def flat(color, count):
    return np.tile(linear(color), (count, 1))


def line(x, middle, half, soft=.0006):
    return 1 - step(half - soft, half + soft, np.abs(x - middle))


def skin(x, y, z, colors, blush=.5, freckles=0.0, lashes=0.0, lip=(.0485, .0232), ears=False):
    """Color, height and roughness of bare skin. Eyelids and lips are painted by distance, so that their edges stay soft."""
    h, ax = z - body.CHIN, np.abs(x)
    front = step(-.05, -.12, y) * (h > -.02)
    blotch = noise(x * 28 + 7, z * 28 + y * 20) * .6 + noise(x * 75, z * 75 + y * 60) * .4
    cheek = np.exp(-(((ax - .096) / .040) ** 2 + ((h - .146) / .032) ** 2)) * front
    bridge = np.exp(-((x / .045) ** 2 + ((h - .172) / .024) ** 2)) * front
    hand = step(.72, .62, z) * (ax > .3)
    ear = step(.162, .176, ax) * step(.085, .11, h) * (1 - step(.215, .24, h)) * ears
    color = mix(flat(colors["Skin"], len(x)), colors["Cheek"], np.clip(blush * (cheek + .35 * bridge + .55 * hand + .7 * ear), 0, 1))
    if freckles:
        cell = .0098
        i, j = np.floor(x / cell).astype(int), np.floor(h / cell).astype(int)
        seed, other = TABLE[(i * 7 + 90) % 256, (j * 13 + 40) % 256], TABLE[(i * 5 + 11) % 256, (j * 3 + 77) % 256]
        far = np.hypot(x / cell % 1 - .5 - .36 * other, h / cell % 1 - .5 - .36 * seed) * cell
        many = np.exp(-((ax / .115) ** 4 + ((h - .160) / .030) ** 2)) * step(-.105, -.135, y)
        color = mix(color, colors["Freckle"], freckles * (seed * .5 + .5 < many) * (1 - step(.0009, .0019, far * (1.15 + .35 * other))))
    u, v = (ax - body.EYE[0]) / body.EYE_OPEN[0], (h - body.EYE[1]) / body.EYE_OPEN[1]
    eye = np.hypot(u, v)
    color = mix(color, colors["Lid"], .8 * (1 - step(1.03, 1.30, eye)) * front)
    if lashes:
        # A dark line on the upper eyelid that ends in a point.
        out = np.clip(u, 0, 1)
        lash = step(-.10, .25, v) * (1 - step(1.10 + .07 * out, 1.16 + .10 * out, eye))
        wing = line(v - .62 * (u - 1), .02, .15 * np.clip(1.50 - u, 0, .5) * 2, .03) * (u > .80) * (u < 1.46)
        color = mix(color, colors["Lash"], lashes * np.maximum(lash, wing) * front)
    mouth = np.hypot(x / lip[0], (h - .050 - .0025 * (x / .045) ** 2) / lip[1])
    mouth = (1 - step(.97, 1.10, mouth)) * front
    color = mix(color, colors["Lip"], mouth)
    height = .00012 * noise(x * 420 + y * 200, z * 420)
    return color * (1 + .035 * blotch)[:, None], height, .58 - .17 * mouth + .05 * blotch


def nose(color, x, y, z, tip, hole=(.0115, .1400), amount=.5):
    """A warmer tip and two nostrils."""
    h = z - body.CHIN
    color = mix(color, tip, amount * step(.19, .15, h))
    dark = np.exp(-(((np.abs(x) - hole[0]) / .0052) ** 2 + ((h - hole[1]) / .0042) ** 2)) * (y < -.16)
    return color * (1 - .50 * dark)[:, None]


def strands(u, v, dark, light, bias=.52):
    """Combed hair: color, height and tone. v goes along it."""
    w = u + .0022 * noise(u * 45, v * 16) + .0010 * noise(u * 130 + 9, v * 45)
    thick, fine = noise(w * 230, v * 2.4), noise(w * 500 + 31, v * 4.5)
    groove = np.minimum(np.abs(noise(w * 118 + 7, v * 1.7)) * 4, 1)
    color = mix(flat(dark, len(u)), light, np.clip(bias + .38 * thick + .28 * fine, 0, 1))
    return color, .0008 * thick + .0006 * fine + .0013 * groove, .60 + .40 * groove


def eye(u, v, y, white, dark, light):
    """The iris is a circle around the middle of (u, v), in meters."""
    r = np.hypot(u, v)
    rays = .5 + .5 * noise(np.arctan2(v, u) * 9 + 50, r * 60)
    iris = mix(flat(dark, len(u)), light, np.clip(rays * step(.0210, .0155, r), 0, 1))
    iris = mix(iris * (1 - .75 * step(.0178, .0216, r))[:, None], "0B0706", 1 - step(.0128, .0144, r))
    return mix(flat(white, len(u)), iris, (1 - step(.0212, .0220, r)) * (y < -.05))


def rib(u, v, wide=.0115):
    """Knitted ribs that go along v: height and tone."""
    ridge = np.abs(np.sin(u / wide * math.pi)) ** .7
    yarn = np.abs(np.sin((v + np.abs(((u / .0062) % 1) - .5) * .004) / .0044 * math.pi))
    return .0024 * ridge + .0008 * yarn, (.66 + .34 * ridge) * (.87 + .13 * yarn)


def knit(u, v, wide=.0105, high=.0080):
    """Plain knitting, rows of small V: height and tone."""
    a = (u / wide) % 1 - .5
    b = (v / high + np.abs(a) * 1.3) % 1
    loop = np.sin(b * math.pi) ** .6 * np.clip(np.sin(np.abs(a) * 2 * math.pi), 0, 1) ** .5
    return .0016 * loop, .70 + .30 * loop


def denim(x, y, z):
    """Twill with places that are worn: height and tone."""
    twill = np.sin((x + y + z) / .0026 * math.pi)
    wear = noise(x * 30, z * 24 + y * 20)
    return .0002 * twill + .0010 * noise(x * 26 + y * 18, z * 20), (.95 + .05 * twill) * (1 + .13 * wear)


def stitches(along, size=.0062):
    return (along / size) % 1 < .62
