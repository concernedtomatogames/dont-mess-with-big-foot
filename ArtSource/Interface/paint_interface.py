"""Paints the paper, the stars and the print of the photos, and makes the sounds of the score.

The colors are the ones of the interface in palette.md. No words in any image: only digits, which are the same in every
language. Run from the repository root with Python, Pillow and NumPy:
  python ArtSource/Interface/paint_interface.py
"""
import math
import os
import wave

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../.."))
OUT = os.path.join(ROOT, "Assets/Interface")
SOUNDS = os.path.join(ROOT, "Assets/Sounds")
CREAM, BROWN, ORANGE = (255, 243, 220), (59, 42, 32), (232, 132, 60)
TAPE, KRAFT = (230, 207, 150), (196, 156, 106)
RATE = 44100
BIG = 4             # painted this many times larger, then reduced
rng = np.random.default_rng(1974)


def cloud(width, height, cell):
    """Soft noise around 0, about -1 to 1."""
    small = rng.normal(size=(max(2, height // cell + 2), max(2, width // cell + 2)))
    small = (small - small.min()) / np.ptp(small) * 255
    image = Image.fromarray(small.astype(np.uint8)).resize((width, height), Image.BICUBIC)
    return np.asarray(image, float) / 127.5 - 1


def paper(width, height, color, strength=1.0):
    """Paper with fibers and faint stains."""
    value = cloud(width, height, 90) * 3 + cloud(width, height, 22) * 1.6 + rng.normal(size=(height, width)) * 1.7
    fibers = Image.new("L", (width, height), 0)
    pen = ImageDraw.Draw(fibers)
    for _ in range(width * height // 5000):
        x, y, a = rng.uniform(0, width), rng.uniform(0, height), rng.uniform(0, math.pi)
        length = rng.uniform(6, 22)
        pen.line([x, y, x + math.cos(a) * length, y + math.sin(a) * length], fill=int(rng.uniform(60, 170)))
    value -= np.asarray(fibers.filter(ImageFilter.GaussianBlur(0.6)), float) / 255 * 9
    return np.clip(np.array(color, float) + value[..., None] * strength * np.array([1.0, 1.05, 1.2]), 0, 255)


def rough_line(length, depth, tooth):
    """How far a torn edge goes in, along its length."""
    x = np.arange(length)
    out = np.zeros(length)
    for cell, share in ((tooth * 6, 0.5), (tooth * 2, 0.3), (tooth * 0.7, 0.2)):
        knots = rng.uniform(0, 1, int(length / cell) + 3)
        out += np.interp(x / cell, np.arange(len(knots)), knots) * share
    return out * depth


def save(rgb, alpha, name, size=None):
    image = Image.fromarray(np.dstack([rgb, alpha]).astype(np.uint8), "RGBA")
    if size:
        image = image.resize(size, Image.LANCZOS)
    image.save(os.path.join(OUT, name + ".png"))


def strip():
    """A strip of paper torn at both ends. Sliced: only its middle stretches."""
    w, h = 640 * 2, 128 * 2
    margin = 12 * 2
    yy, xx = np.mgrid[0:h, 0:w]
    left, right = margin + rough_line(h, 26, 9), w - margin - rough_line(h, 26, 9)
    top, bottom = margin + rough_line(w, 4, 40), h - margin - rough_line(w, 4, 40)
    inside = np.minimum.reduce([xx - left[:, None], right[:, None] - xx, yy - top[None], bottom[None] - yy])
    alpha = np.clip(inside + 0.5, 0, 1)
    rgb = paper(w, h, CREAM)
    # A torn edge shows the white inside of the paper.
    ends = np.minimum(xx - left[:, None], right[:, None] - xx)
    torn = np.clip(1 - ends / 7, 0, 1)[..., None]
    rgb = rgb * (1 - torn) + np.array([255, 252, 244]) * torn
    rgb -= np.clip(1 - np.abs(ends - 9) / 3, 0, 1)[..., None] * 9
    shadow = Image.fromarray((alpha * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(7))
    shadow = np.asarray(ImageChops.offset(shadow, 2, 8), float) / 255 * 0.42
    out = alpha + shadow * (1 - alpha)
    rgb = (rgb * alpha[..., None] + np.array([40, 26, 18]) * (shadow * (1 - alpha))[..., None]) / np.maximum(out, 1e-4)[..., None]
    save(rgb, out * 255, "Strip", (w // 2, h // 2))


def star_shape(size, radius, inner=0.52, wobble=0.0, turn=0.0):
    """A chubby star with round points."""
    image = Image.new("L", (size, size), 0)
    points = []
    for i in range(10):
        r = radius * (1 if i % 2 == 0 else inner) * (1 + rng.uniform(-wobble, wobble))
        a = -math.pi / 2 + i * math.pi / 5 + turn
        points.append((size / 2 + math.cos(a) * r, size / 2 + math.sin(a) * r))
    ImageDraw.Draw(image).polygon(points, fill=255)
    soft = image.filter(ImageFilter.GaussianBlur(size * 0.028))
    return soft.point(lambda v: max(0, min(255, int((v - 110) * 9))))


def grown(mask, pixels):
    return mask.filter(ImageFilter.GaussianBlur(pixels)).point(lambda v: min(255, int(v * 12)) if v > 6 else 0)


def stars():
    s = 128 * BIG
    body = star_shape(s, s * 0.40, wobble=0.02)
    line = grown(body, s * 0.022)
    b, l = np.asarray(body, float) / 255, np.asarray(line, float) / 255
    yy = np.mgrid[0:s, 0:s][0] / s
    fill = np.array([250, 176, 60]) * (1 - yy[..., None]) + np.array(ORANGE) * yy[..., None]
    shine = np.asarray(ImageChops.offset(body, -int(s * 0.03), -int(s * 0.04)).filter(ImageFilter.GaussianBlur(s * 0.02)), float) / 255
    fill = fill + (np.array([255, 226, 150]) - fill) * (np.clip(shine - 0.6, 0, 1) * (0.55 - yy).clip(0))[..., None] * 2.2
    rgb = fill * b[..., None] + np.array(BROWN) * (1 - b[..., None])
    save(rgb, l * 255, "Star", (128, 128))
    hollow = np.clip(l - np.asarray(body.filter(ImageFilter.MinFilter(9)), float) / 255, 0, 1)
    save(np.ones((s, s, 3)) * np.array([150, 130, 110]), hollow * 150, "StarEmpty", (128, 128))


def digits():
    """0 to 9 in a row, white, for the points written on each photo. Each one has a cell of the same size."""
    cell, tall = 64 * BIG, 96 * BIG
    font = ImageFont.truetype(os.path.join(ROOT, "Assets/Fonts/PatrickHand-Regular.ttf"), 88 * BIG)
    sheet = Image.new("L", (cell * 10, tall), 0)
    pen = ImageDraw.Draw(sheet)
    for n in range(10):
        pen.text((cell * (n + 0.5), tall * 0.52), str(n), font=font, fill=255, anchor="mm")
    alpha = np.asarray(sheet, float)
    save(np.ones((tall, cell * 10, 3)) * 255, alpha, "Digits", (640, 96))


def print_paper():
    """The front of a print, 88 x 107 mm. The picture goes in the square hole, which the game knows by the same numbers."""
    w, h = 1024, 1245
    scale = w / 88
    rgb = paper(w, h, (249, 244, 232), 0.8)
    yy, xx = np.mgrid[0:h, 0:w]
    edge = np.minimum.reduce([xx, w - 1 - xx, yy, h - 1 - yy]) / scale
    rgb -= (np.clip(1 - edge / 1.4, 0, 1) ** 2 * 20)[..., None]
    x0, y0, side = 5.5 * scale, 7 * scale, 77 * scale
    hole = Image.new("L", (w, h), 0)
    ImageDraw.Draw(hole).rounded_rectangle([x0, y0, x0 + side, y0 + side], radius=1.2 * scale, fill=255)
    inside = np.asarray(hole, float) / 255
    # The paper is a little higher than the picture, so it leaves a line of shade around it.
    rim = np.asarray(hole.filter(ImageFilter.GaussianBlur(5)), float) / 255 * (1 - inside)
    rgb -= (rim * 34)[..., None]
    save(np.clip(rgb, 0, 255), (1 - inside) * 255, "PrintPaper", (512, 622))


def footprint():
    """What Bigfoot's foot leaves on a print: mud, creases and dirt. It goes over the whole print."""
    w, h = 1024, 1244
    foot = Image.new("L", (w, h), 0)
    pen = ImageDraw.Draw(foot)
    # The sole, narrower in the middle, and five fat toes.
    pen.ellipse([330, 760, 690, 1190], fill=255)
    pen.ellipse([270, 330, 750, 880], fill=255)
    pen.polygon([(290, 640), (345, 960), (675, 960), (735, 640)], fill=255)
    for x, y, r in ((285, 235, 92), (440, 165, 74), (570, 170, 66), (685, 220, 60), (780, 305, 54)):
        pen.ellipse([x - r, y - r * 1.15, x + r, y + r * 1.15], fill=255)
    foot = foot.filter(ImageFilter.GaussianBlur(7)).rotate(-13, Image.BICUBIC, center=(w / 2, h / 2))
    mud = np.asarray(foot, float) / 255
    # The mud is thicker in some places, and at the edge.
    thick = np.clip(0.8 + cloud(w, h, 60) * 0.22 + cloud(w, h, 14) * 0.16, 0.35, 0.97)
    rim = np.clip(mud - np.asarray(foot.filter(ImageFilter.GaussianBlur(26)), float) / 255, 0, 1)
    alpha = mud * np.clip(thick + rim * 0.5, 0, 1)
    rgb = np.ones((h, w, 3)) * np.array([92, 62, 40.0]) + (cloud(w, h, 18) * 13)[..., None] - (rim * 45)[..., None]
    # The paper is dirty everywhere, and creased.
    dirt = np.clip(0.2 + cloud(w, h, 130) * 0.16, 0, 1)
    folds = Image.new("L", (w, h), 0)
    lights = Image.new("L", (w, h), 0)
    for _ in range(9):
        a, x, y = rng.uniform(0, math.pi), rng.uniform(150, w - 150), rng.uniform(150, h - 150)
        points = [(x + math.cos(a) * d + rng.uniform(-14, 14), y + math.sin(a) * d + rng.uniform(-14, 14)) for d in range(-520, 521, 130)]
        ImageDraw.Draw(folds).line(points, fill=190, width=6)
        ImageDraw.Draw(lights).line([(px + 6, py + 6) for px, py in points], fill=170, width=5)
    spots = ImageDraw.Draw(folds)
    for _ in range(90):
        x, y, r = rng.uniform(0, w), rng.uniform(0, h), rng.uniform(2, 11)
        spots.ellipse([x - r, y - r, x + r, y + r], fill=220)
    fold, light = (np.asarray(one.filter(ImageFilter.GaussianBlur(1.6)), float) / 255 for one in (folds, lights))
    alpha = np.maximum.reduce([alpha, dirt, fold * 0.8, light * 0.6])
    rgb = rgb * (1 - light[..., None] * 0.7) + np.array([235, 224, 204]) * light[..., None] * 0.7
    rgb = rgb * (1 - fold[..., None] * 0.4)
    save(np.clip(rgb, 0, 255), alpha * 255, "Footprint", (512, 622))


def sound(name, samples, peak):
    samples = samples / np.abs(samples).max() * peak
    with wave.open(os.path.join(SOUNDS, name + ".wav"), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((samples * 32767).astype("<i2").tobytes())


def low(samples, hertz):
    """One-pole low-pass filter."""
    k = 1 - math.exp(-2 * math.pi * hertz / RATE)
    out, last = np.empty_like(samples), 0.0
    for i, value in enumerate(samples):
        last += k * (value - last)
        out[i] = last
    return out


def sounds():
    t = np.arange(int(RATE * 0.22)) / RATE
    noise = rng.normal(size=len(t))
    # A rubber stamp on a wooden desk: a slap, then a thump.
    thump = np.sin(2 * np.pi * (70 * t + 55 * (1 - np.exp(-t * 38)) / 38)) * np.exp(-t * 26)
    slap = low(noise, 2600) * np.exp(-t * 95)
    wood = np.sin(2 * np.pi * 310 * t) * np.exp(-t * 60) * 0.25
    sound("stamp", thump + slap * 1.5 + wood, 0.85)
    # The motor that pushes the print out.
    t = np.arange(int(RATE * 0.75)) / RATE
    turn = 2 * np.pi * np.cumsum(118 + 14 * np.minimum(t / 0.08, 1) - 10 * np.maximum(t - 0.55, 0)) / RATE
    motor = np.sign(np.sin(turn)) * 0.35 + np.sin(turn * 3.02) * 0.4 + np.sin(turn * 7.1) * 0.22
    motor = low(motor + rng.normal(size=len(t)) * 0.5, 2300) * (1 + 0.25 * np.sin(2 * np.pi * 27 * t))
    shape = np.minimum(t / 0.03, 1) * np.clip((0.75 - t) / 0.12, 0, 1)
    sound("print", motor * shape, 0.5)
    # Paper against paper.
    t = np.arange(int(RATE * 0.16)) / RATE
    rub = rng.normal(size=len(t))
    rub = low(rub, 5200) - low(rub, 900)
    sound("paper", rub * np.sin(np.pi * np.clip(t / 0.16, 0, 1)) ** 1.5 * (0.6 + 0.4 * np.sin(2 * np.pi * 21 * t)), 0.5)


def stomp_sound():
    """A huge foot on the ground, and paper that crumples under it."""
    t = np.arange(int(RATE * 0.6)) / RATE
    noise = rng.normal(size=len(t))
    boom = np.sin(2 * np.pi * (44 * t + 60 * (1 - np.exp(-t * 26)) / 26)) * np.exp(-t * 11)
    slap = low(noise, 900) * np.exp(-t * 45) * 2.2
    crackle = (low(noise, 6000) - low(noise, 1500)) * (rng.random(len(t) // 400 + 1).repeat(400)[:len(t)] ** 3)
    sound("stomp", boom + slap + crackle * np.exp(-t * 7) * np.clip(t / 0.02, 0, 1) * 0.9, 0.9)


def crack():
    """Broken glass around one hit: a small hole, long cracks that split and short ones between them."""
    s = 1024
    dark, light = Image.new("L", (s, s), 0), Image.new("L", (s, s), 0)
    pens = ImageDraw.Draw(dark), ImageDraw.Draw(light)
    arms = 11

    def line(points, width):
        pens[0].line(points, fill=235, width=width, joint="curve")
        pens[1].line([(x + width * 0.7, y + width * 0.7) for x, y in points], fill=200, width=max(2, width // 2), joint="curve")

    rays = []
    for i in range(arms):
        turn = (i + rng.uniform(-0.3, 0.3)) * 2 * math.pi / arms
        reach = s * rng.uniform(0.22, 0.48)
        points = [(s / 2, s / 2)]
        for step in range(1, 8):
            turn += rng.uniform(-0.12, 0.12)
            far = reach * step / 7
            points.append((s / 2 + math.cos(turn) * far, s / 2 + math.sin(turn) * far))
        for j in range(7):
            line(points[j:j + 2], max(2, 9 - j))
        x, y = points[4]
        split = turn + rng.choice([-1, 1]) * rng.uniform(0.35, 0.7)
        line([(x, y), (x + math.cos(split) * reach * 0.35, y + math.sin(split) * reach * 0.35)], 3)
        rays.append(points)
    for ring in (1, 2, 4):
        for i in range(arms):
            if rng.random() < 0.72:
                line([rays[i][ring], rays[(i + 1) % arms][ring]], 4)
    pens[0].ellipse([s / 2 - 20, s / 2 - 17, s / 2 + 20, s / 2 + 17], fill=255)
    d, l = (np.asarray(one.filter(ImageFilter.GaussianBlur(1.2)), float) / 255 for one in (dark, light))
    rgb = np.ones((s, s, 3)) * np.array([24, 20, 18.0]) * (1 - l[..., None]) + np.array([255, 250, 238]) * l[..., None]
    save(rgb, np.maximum(d * 0.92, l * 0.8) * 255, "Crack", (512, 512))


def bolt():
    """The flash is on: a chubby bolt, white, so the game gives it its color."""
    s = 128 * BIG
    image = Image.new("L", (s, s), 0)
    shape = [(0.60, 0.06), (0.20, 0.56), (0.45, 0.56), (0.37, 0.94), (0.80, 0.40), (0.54, 0.40)]
    ImageDraw.Draw(image).polygon([(x * s, y * s) for x, y in shape], fill=255)
    soft = image.filter(ImageFilter.GaussianBlur(s * 0.02)).point(lambda v: max(0, min(255, int((v - 100) * 9))))
    save(np.ones((s, s, 3)) * 255, np.asarray(soft, float), "Bolt", (128, 128))


def empty_sound():
    """The button of a camera without film: two small dry clicks."""
    t = np.arange(int(RATE * 0.12)) / RATE
    noise = rng.normal(size=len(t))

    def click(at, strength):
        since = np.clip(t - at, 0, None)
        return (t >= at) * strength * (low(noise, 5200) * np.exp(-since * 420) + np.sin(2 * np.pi * 1450 * since) * np.exp(-since * 260) * 0.35)

    sound("empty", click(0.0, 1.0) + click(0.045, 0.55), 0.6)



def engine_sound():
    """The old van, in a loop of one second: a low motor that misses a beat, and a loose exhaust pipe."""
    t = np.arange(RATE) / RATE
    noise = low(rng.normal(size=len(t) * 2), 900)[len(t):]
    beats = 14
    out = np.zeros(len(t))
    for i in range(beats):
        # Whole beats, and each one wraps around the end, so the loop has no seam.
        since = (t - i / beats) % 1.0
        strength = 0.45 if i % 7 == 5 else 1.0
        out += strength * np.exp(-since * 26) * (np.sin(2 * np.pi * 56 * since) + 0.5 * np.sin(2 * np.pi * 112 * since))
        out += strength * np.exp(-since * 48) * noise * 1.4
    hum = 0.12 * np.sin(2 * np.pi * 42 * t)
    sound("engine", out + hum, 0.8)


def tape():
    """A piece of old masking tape: the paper shows through it, and the cutter left teeth at both ends."""
    w, h = 256 * 2, 84 * 2
    yy, xx = np.mgrid[0:h, 0:w]
    teeth = np.abs((np.arange(h) / 13.0) % 1 - 0.5) * 2 * 11
    left, right = 10 + teeth, w - 10 - np.roll(teeth, 6)
    top, bottom = 10 + rough_line(w, 2, 60), h - 10 - rough_line(w, 2, 60)
    inside = np.minimum.reduce([xx - left[:, None], right[:, None] - xx, yy - top[None], bottom[None] - yy])
    alpha = np.clip(inside + 0.5, 0, 1)
    rgb = paper(w, h, TAPE, 1.6)
    # Small wrinkles across it, and a bit darker at the edges, where it has collected dust.
    creases = np.interp(np.arange(w), np.arange(0, w + 8, 8), rng.normal(size=w // 8 + 1))
    rgb += (creases * 3.2)[None, :, None]
    rgb -= np.clip(1 - inside / 9, 0, 1)[..., None] * 16
    save(np.clip(rgb, 0, 255), alpha * 218, "Tape", (w // 2, h // 2))


def stamp():
    """The frame of a rubber stamp. White, so the game gives it its color. The ink didn't reach everywhere."""
    w, h = 512 * 2, 176 * 2
    image = Image.new("L", (w, h), 0)
    pen = ImageDraw.Draw(image)
    pen.rounded_rectangle([14, 14, w - 14, h - 14], 54, outline=255, width=20)
    pen.rounded_rectangle([46, 46, w - 46, h - 46], 34, outline=255, width=7)
    ink = np.asarray(image.filter(ImageFilter.GaussianBlur(1.6)), float) / 255
    worn = 0.86 + 0.34 * cloud(w, h, 70) + 0.22 * cloud(w, h, 9)
    save(np.ones((h, w, 3)) * 255, np.clip(ink * np.clip(worn, 0.12, 1), 0, 1) * 255, "Stamp", (w // 2, h // 2))


def page():
    """A page of the scrapbook: thick brown paper with worn edges and its shadow. Sliced: only its middle stretches."""
    s, margin = 512 * 2, 26 * 2
    yy, xx = np.mgrid[0:s, 0:s]
    sides = [margin + rough_line(s, 7, 46) for _ in range(4)]
    inside = np.minimum.reduce([xx - sides[0][:, None], s - sides[1][:, None] - xx, yy - sides[2][None], s - sides[3][None] - yy])
    alpha = np.clip(inside + 0.5, 0, 1)
    rgb = paper(s, s, KRAFT, 1.5)
    rgb -= np.clip(1 - inside / 60, 0, 1)[..., None] * np.array([20, 20, 18])
    rgb += np.clip(1 - inside / 5, 0, 1)[..., None] * 34
    shadow = Image.fromarray((alpha * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(14))
    shadow = np.asarray(ImageChops.offset(shadow, 4, 14), float) / 255 * 0.45
    out = alpha + shadow * (1 - alpha)
    rgb = (rgb * alpha[..., None] + np.array([40, 26, 18]) * (shadow * (1 - alpha))[..., None]) / np.maximum(out, 1e-4)[..., None]
    save(np.clip(rgb, 0, 255), out * 255, "Page", (s // 2, s // 2))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    strip()
    stars()
    digits()
    print_paper()
    sounds()
    # Last, so that the images and sounds before them stay the same.
    footprint()
    stomp_sound()
    crack()
    bolt()
    empty_sound()
    engine_sound()
    tape()
    stamp()
    page()
