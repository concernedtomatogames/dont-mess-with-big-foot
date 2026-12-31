"""Makes the music, the forest, the rain, the footsteps, the TV, and the sounds of the dog and the distractions.

In a loop, whatever goes past the end comes back at the start, also the echo and the wind, so there is no seam. At the end
it measures every file and stops if one clips or has a click where it starts again. Run from the repository root with Python and NumPy:
  python ArtSource/Sounds/make_sounds.py [name of a file]
"""
import math
import os
import sys
import wave

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../.."))
OUT = os.path.join(ROOT, "Assets/Sounds")
RATE = 44100
rng = np.random.default_rng(1974)


# --- Tools ---

def hertz(note):
    """Of a MIDI note: 69 is the A of an orchestra."""
    return 440.0 * 2 ** ((note - 69) / 12)


def seconds(length):
    return np.arange(int(RATE * length)) / RATE


def noise(count, low, high, slope=0.0):
    """Noise between two frequencies, about -1 to 1. Its end continues in its start. A slope of -1 loses 6 dB per octave."""
    f = np.fft.rfftfreq(count, 1 / RATE)
    shape = 1 / (1 + (low / np.maximum(f, 1e-3)) ** 4) / (1 + (f / high) ** 4)
    shape *= (np.maximum(f, 20) / 1000) ** slope
    out = np.fft.irfft(np.fft.rfft(rng.normal(size=count)) * shape, count)
    return out / (out.std() * 3)


def put(track, at, sound, gain=1.0, pan=0.0):
    """Adds a mono sound to a stereo loop. Pan goes from -1, left, to 1."""
    where = (int(at) + np.arange(len(sound))) % len(track)
    turn = (pan + 1) * math.pi / 4
    np.add.at(track, where, sound[:, None] * gain * np.array([math.cos(turn), math.sin(turn)]) * math.sqrt(2))


def echo(track, share, length, bright=3500):
    """The air around the instruments. It also goes around the loop."""
    count = len(track)
    t = np.arange(min(count, int(RATE * length * 1.5))) / RATE
    out = np.empty_like(track)
    for side in range(track.shape[1]):
        answer = np.zeros(count)
        answer[:len(t)] = noise(len(t), 150, bright) * 10 ** (-3 * t / length) * np.minimum(t / 0.012, 1)
        answer /= np.sqrt((answer ** 2).sum())
        out[:, side] = np.fft.irfft(np.fft.rfft(track[:, side]) * np.fft.rfft(answer), count)
    return track + out * share


def pluck(note, length, bright=1.0, ring=1.0):
    """A string. High harmonics fade first."""
    t = seconds(length)
    first = hertz(note)
    out = np.zeros(len(t))
    for n in range(1, 26):
        f = first * n * math.sqrt(1 + 0.00012 * n * n)
        if f > 11000:
            break
        level = abs(math.sin(math.pi * n * 0.21)) / n ** (1.75 - 0.6 * bright)
        out += level * np.sin(2 * np.pi * f * t) * np.exp(-t * (1.1 + 0.55 * n + first / 330) / ring)
    out += noise(len(t), 1200, 5000) * np.exp(-t * 260) * 0.25 * bright
    return out * np.minimum(t / 0.0015, 1) * np.clip((length - t) / 0.06, 0, 1)


def deep(note, length):
    """A double bass, with enough above it for small speakers."""
    t = seconds(length)
    first = hertz(note)
    out = sum(level * np.sin(2 * np.pi * first * n * t) * np.exp(-t * (1.0 + 0.8 * n))
              for n, level in ((1, 1.0), (2, 0.55), (3, 0.32), (4, 0.14), (5, 0.07)))
    out += noise(len(t), 300, 1200) * np.exp(-t * 90) * 0.18
    return out * np.minimum(t / 0.006, 1) * np.clip((length - t) / 0.09, 0, 1)


def save(name, samples, peak):
    """Peak goes from 0 to 1. A sound with two columns is stereo."""
    samples = samples / np.abs(samples).max() * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as file:
        file.setnchannels(1 if samples.ndim == 1 else samples.shape[1])
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(np.round(samples * 32767).astype("<i2").tobytes())


# --- Calm music: G major, 70 beats per minute, eight bars ---

CALM_BEAT = 37800       # samples, exactly 70 per minute
CALM_LOOP = CALM_BEAT * 32

# The bass, the two low strings and the four high ones.
CALM_CHORDS = [
    (31, (43, 50), (55, 59, 62, 67)),   # G
    (28, (40, 47), (55, 59, 62, 67)),   # E minor 7
    (36, (48, 43), (52, 55, 62, 64)),   # C with a 9
    (38, (50, 45), (57, 62, 66, 64)),   # D
    (35, (47, 50), (55, 59, 62, 67)),   # G over B
    (36, (48, 43), (55, 60, 64, 67)),   # C
    (33, (45, 52), (55, 60, 64, 67)),   # A minor 7
    (38, (50, 45), (57, 60, 62, 66)),   # D 7
]

# Of each bar: note, beat and length in beats. A question of four bars, and its answer.
CALM_MELODY = [
    [(74, 0, 1), (71, 1, .5), (74, 1.5, .5), (76, 2, 1.7)],
    [(74, 0, 1), (71, 1, 1), (69, 2, .5), (67, 2.5, 1.3)],
    [(67, 0, .5), (69, .5, .5), (71, 1, 1), (76, 2, 1.7)],
    [(74, 0, 1.5), (69, 1.5, 1.9)],
    [(74, 0, 1), (71, 1, .5), (74, 1.5, .5), (79, 2, 1.7)],
    [(76, 0, 1), (74, 1, .5), (72, 1.5, .5), (76, 2, 1.7)],
    [(72, 0, .5), (71, .5, .5), (69, 1, 1), (72, 2, 1), (71, 3, .5), (69, 3.5, .5)],
    [(67, 0, .5), (66, .5, .5), (69, 1, 1.8)],
]


def calm_time(beat):
    """In samples. The second half of each beat comes a bit late, like someone who isn't in a hurry."""
    whole, half = divmod(beat, 1)
    return (whole + (0.56 if half == 0.5 else half)) * CALM_BEAT


def calm():
    guitar, low, drums = (np.zeros((CALM_LOOP, 2)) for _ in range(3))
    for bar, (root, basses, strings) in enumerate(CALM_CHORDS):
        for step, string in enumerate(("low", 1, 2, 3, "high", 1, 3, 2)):
            note = basses[0] if string == "low" else basses[1] if string == "high" else strings[string]
            loud = (0.95 if step in (0, 4) else 0.62) * rng.uniform(0.86, 1.08)
            at = calm_time(bar * 4 + step / 2) + rng.uniform(0, 0.008) * RATE
            put(guitar, at, pluck(note, 2.6, 0.55, 1.3), loud, -0.25 + 0.06 * (step % 4))
        # The rest of the chord with the first beat, one string after another.
        for i, note in enumerate(strings[:2] if bar % 2 else strings[:3]):
            put(guitar, calm_time(bar * 4) + (0.012 + 0.018 * i) * RATE, pluck(note, 2.6, 0.45, 1.3), 0.34, -0.2)
        put(low, calm_time(bar * 4), deep(root, 1.9), 1.0)
        put(low, calm_time(bar * 4 + 2.5), deep(root, 0.55), 0.45)
        put(low, calm_time(bar * 4 + 3), deep(root + 7 if root < 34 else root - 5, 0.8), 0.6)
        # A shaker, and two fingers on the wood of the guitar.
        for step in range(8):
            t = seconds(0.11)
            shake = noise(len(t), 3800, 9000) * np.sin(np.pi * np.clip(t / 0.10, 0, 1)) ** 2
            put(drums, calm_time(bar * 4 + step / 2), shake, (0.5 if step % 2 else 0.28) * rng.uniform(0.85, 1.1), 0.35)
        for beat in (1, 3):
            t = seconds(0.16)
            tap = np.sin(2 * np.pi * 185 * t) * np.exp(-t * 45) + noise(len(t), 400, 1800) * np.exp(-t * 90) * 0.5
            put(drums, calm_time(bar * 4 + beat), tap, 0.62, -0.1)
    mix = guitar * 0.55 + low * 0.55 + drums * 0.24
    save("music-calm", echo(mix, 0.22, 1.5), 0.6)


def whistle(notes, count, beat_time):
    """One voice that slides a little from note to note."""
    pitch, level, blow = np.zeros(count), np.zeros(count), np.zeros(count)
    last = notes[0][0]
    for note, start, length in notes:
        begin, end = int(beat_time(start)), int(beat_time(start + length))
        t = np.arange(end - begin) / RATE
        slide = last + (note - last) * (1 - np.exp(-t / 0.018))
        tremble = 0.16 * np.sin(2 * np.pi * 5.3 * t) * np.clip((t - 0.25) / 0.35, 0, 1)
        pitch[begin:end] = slide + tremble
        shape = np.minimum(t / 0.05, 1) * np.clip((t[-1] - t) / 0.09, 0, 1) * (0.8 + 0.2 * np.exp(-t * 2.5))
        level[begin:end] = shape
        blow[begin:end] = np.exp(-t * 22) * 0.5 + 0.12
        last = note
    turn = 2 * np.pi * np.cumsum(hertz(pitch) * (level > 0)) / RATE
    # The breath sounds around the note.
    air = noise(count, 5, 90)
    voice = np.sin(turn) + 0.16 * np.sin(2 * turn) + 0.05 * np.sin(3 * turn)
    return (voice + np.sin(turn) * air * 0.25 + noise(count, 900, 3500) * blow * 0.28) * level


def calm_melody():
    notes = [(note, bar * 4 + beat, length) for bar, line in enumerate(CALM_MELODY) for note, beat, length in line]
    track = np.zeros((CALM_LOOP, 1))
    # The last note ends before the loop does, so only the echo goes around.
    track[:, 0] = whistle(notes, CALM_LOOP, calm_time)
    save("music-calm-melody", echo(track, 0.35, 1.8)[:, 0], 0.5)


# --- Chase music: E minor, 150 beats per minute, sixteen bars ---

CHASE_BEAT = 17640
CHASE_LOOP = CHASE_BEAT * 64

# The bass, and the four strings of the banjo.
EM, AM, C, B7 = (40, (64, 67, 71, 76)), (45, (64, 69, 72, 76)), (36, (64, 67, 72, 76)), (35, (63, 66, 69, 71))
CHASE_CHORDS = [EM, EM, EM, EM, AM, AM, EM, EM, C, C, B7, B7, EM, EM, C, B7]

# Eighths, two bars each. 0 is a rest and None holds the note.
SNEAKY = [76, 0, 76, 75, 76, 79, 0, 76, 82, 81, 79, 76, 74, 75, 76, 0]
AGAIN = [76, 0, 76, 75, 76, 79, 0, 76, 74, 71, 70, 69, 67, 69, 71, 0]
HIGHER = [81, 0, 81, 80, 81, 84, 0, 81, 87, 86, 84, 81, 79, 80, 81, 0]
RISING = [79, None, None, 76, 79, None, 84, None, 83, None, 79, None, 76, None, 79, 0]
WORSE = [78, None, None, 75, 78, None, 81, None, 83, None, 81, 78, 81, 78, 75, 0]
BACK = [79, 0, 79, 78, 79, 0, 84, 0, 71, 73, 75, 76, 78, 79, 81, 83]
CHASE_MELODY = SNEAKY + AGAIN + HIGHER + AGAIN + RISING + WORSE + SNEAKY + BACK


def horn(note, length, bright=1.0):
    """Half trumpet and half kazoo."""
    t = seconds(length)
    out = np.zeros(len(t))
    opens = 0.55 + 0.45 * np.minimum(t / 0.05, 1) * np.exp(-t * 1.2)
    for wrong in (0.9975, 1.003):
        turn = 2 * np.pi * hertz(note) * wrong * t + 0.012 * hertz(note) / 6 * np.sin(2 * np.pi * 6 * t)
        for n in range(1, 13):
            if hertz(note) * n > 9000:
                break
            out += np.sin(n * turn) / n ** 1.15 * opens ** ((n - 1) * 0.5 / bright)
    return out * np.minimum(t / 0.008, 1) * np.clip((length - t) / 0.03, 0, 1) * np.exp(-t * 0.9)


def kick():
    t = seconds(0.26)
    return np.sin(2 * np.pi * (52 * t + 95 * (1 - np.exp(-t * 34)) / 34)) * np.exp(-t * 15) + noise(len(t), 800, 3000) * np.exp(-t * 230) * 0.4


def snare(length=0.16):
    t = seconds(length)
    return noise(len(t), 900, 8000) * np.exp(-t * 26) * 1.3 + np.sin(2 * np.pi * 205 * t) * np.exp(-t * 34) * 0.6


def tom(pitch):
    t = seconds(0.3)
    return np.sin(2 * np.pi * (pitch * t + pitch * 0.5 * (1 - np.exp(-t * 28)) / 28)) * np.exp(-t * 12)


def chase():
    low, banjo, lead, drums = (np.zeros((CHASE_LOOP, 2)) for _ in range(4))
    eighth, sixteenth = CHASE_BEAT // 2, CHASE_BEAT // 4
    for bar, (root, strings) in enumerate(CHASE_CHORDS):
        start = bar * 4 * CHASE_BEAT
        # The bass runs, and stumbles down at the end of the bar.
        for step, up in enumerate((0, 0, 12, 0, 10, 0, 7, 6)):
            put(low, start + step * eighth, deep(root + up, 0.2), 1.0 if step % 2 == 0 else 0.75)
        for step, string in enumerate((0, 1, 2, 3, 1, 2, 3, 0, 1, 2, 3, 1, 2, 3, 1, 2)):
            loud = (0.9 if string == 3 or step % 4 == 0 else 0.55) * rng.uniform(0.88, 1.06)
            put(banjo, start + step * sixteenth, pluck(strings[string], 0.42, 1.25, 0.32), loud, -0.4)
        # His feet, on every beat.
        for beat in range(4):
            put(drums, start + beat * CHASE_BEAT, kick(), 1.0 if beat % 2 == 0 else 0.8)
            t = seconds(0.05)
            put(drums, start + beat * CHASE_BEAT + eighth, noise(len(t), 5000, 11000) * np.exp(-t * 70), 0.5, 0.3)
        put(drums, start + CHASE_BEAT, snare(), 0.72, 0.05)
        if bar % 4 == 3:
            for step in range(8):
                put(drums, start + 2 * CHASE_BEAT + step * sixteenth, tom((190, 165, 140, 110)[step // 2]), 0.5 + 0.06 * step, 0.5 - 0.14 * step)
        else:
            put(drums, start + 3 * CHASE_BEAT, snare(), 0.72, 0.05)
            put(drums, start + 3 * CHASE_BEAT + 3 * sixteenth, snare(0.08), 0.32, 0.05)
        # The middle has short chords against the beat.
        if 8 <= bar < 12:
            for step in (3, 6):
                for note in strings[:3]:
                    put(lead, start + step * eighth, horn(note - 12, 0.13, 0.8), 0.35, -0.15)
    i = 0
    while i < len(CHASE_MELODY):
        held = 1
        while i + held < len(CHASE_MELODY) and CHASE_MELODY[i + held] is None:
            held += 1
        if CHASE_MELODY[i]:
            put(lead, i * eighth, horn(CHASE_MELODY[i], held * eighth / RATE * 0.86), 1.0, 0.2)
        i += held
    mix = low * 0.46 + banjo * 0.46 + lead * 0.2 + drums * 0.56
    mix = echo(mix, 0.09, 0.7)
    # Everything a bit too loud, on purpose.
    save("music-chase", np.tanh(mix / np.abs(mix).max() * 1.5), 0.8)


# --- The forest ---

FOREST_LOOP = RATE * 30


def wind(low, high, slope, deepest):
    """Different for each ear. It comes and goes in whole waves, so it ends as it starts."""
    t = np.arange(FOREST_LOOP) / FOREST_LOOP
    both = noise(FOREST_LOOP, low, high, slope)
    out = np.empty((FOREST_LOOP, 2))
    for side in range(2):
        gusts = sum(np.sin(2 * np.pi * (n * t + rng.random())) / n for n in (1, 2, 3, 5))
        gusts = (gusts - gusts.min()) / np.ptp(gusts)
        out[:, side] = (both * 0.5 + noise(FOREST_LOOP, low, high, slope)) * (deepest + (1 - deepest) * gusts)
    return out


def sing(points, length, trill=0.0, trill_rate=0.0):
    """A bird: it goes through some frequencies, evenly spaced in time."""
    t = seconds(length)
    f = np.interp(t / length, np.linspace(0, 1, len(points)), points) * (1 + trill * np.sin(2 * np.pi * trill_rate * t))
    turn = 2 * np.pi * np.cumsum(f) / RATE
    return (np.sin(turn) + 0.12 * np.sin(2 * turn)) * np.sin(np.pi * t / length) ** 0.7


def day():
    birds = np.zeros((FOREST_LOOP, 2))

    def phrase(at, pan, gain, notes):
        for wait, points, length, *trill in notes:
            at += wait
            put(birds, at * RATE, sing(points, length, *trill), gain * rng.uniform(0.85, 1.1), pan)

    # Two high notes like a gate that needs oil, again and again.
    for at, pan, gain in ((2.0, -0.7, 0.42), (13.5, 0.5, 0.25), (24.6, -0.6, 0.38)):
        phrase(at, pan, gain, [(0.0 if i == 0 else 0.24, (5200, 5100) if i % 2 == 0 else (4150, 4000), 0.13) for i in range(6)])
    # A clear song that falls down and ends in a trill.
    for at, pan, gain in ((6.4, 0.75, 0.5), (18.7, 0.65, 0.42)):
        phrase(at, pan, gain, [(0, (2900, 3500, 3300), 0.22), (0.34, (3600, 3000), 0.18), (0.27, (3000, 2600, 2900), 0.24),
                               (0.33, (2500, 2700), 0.5, 0.06, 26)])
    # One far away that says its name.
    for at, pan, gain in ((9.8, -0.2, 0.2), (22.2, 0.1, 0.24), (28.9, -0.3, 0.2)):
        phrase(at, pan, gain, [(0, (1480, 1430), 0.3), (0.46, (1180, 1150), 0.42)])
    # Small ones that talk.
    for at in (4.6, 11.7, 16.2, 21.0, 27.4):
        pan = rng.uniform(-0.9, 0.9)
        phrase(at, pan, 0.16, [(rng.uniform(0.09, 0.2), (rng.uniform(4800, 6200), rng.uniform(5600, 7000)), 0.05) for _ in range(rng.integers(3, 7))])
    leaves = wind(700, 6500, -0.75, 0.25)
    save("forest-day", leaves * 0.12 + wind(120, 700, -0.8, 0.5) * 0.12 + echo(birds, 0.6, 1.6, 5000) * 0.3, 0.6)


def night():
    singers = np.zeros((FOREST_LOOP, 2))
    # Crickets. Each one has its own note, its own hurry and a whole number of songs in the loop.
    for note, songs, pulses, pan, gain in ((4350, 41, 3, -0.8, 0.5), (4720, 34, 4, 0.7, 0.42), (3980, 27, 3, 0.2, 0.22), (5150, 52, 2, -0.3, 0.16)):
        t = seconds(0.022)
        pulse = np.sin(2 * np.pi * note * t) * np.sin(np.pi * t / 0.022)
        first = rng.random()
        for song in range(songs):
            # Sometimes they stop to listen.
            if rng.random() < 0.12:
                continue
            at = (song + first) * FOREST_LOOP / songs + rng.normal() * 0.012 * RATE
            for i in range(pulses):
                put(singers, at + i * 0.036 * RATE, pulse, gain * (0.7 + 0.3 * i / pulses), pan)
    # An owl on one side, and another one that answers from far away.
    calls = np.zeros((FOREST_LOOP, 2))
    for at, pan, gain, pitch in ((7.0, 0.6, 0.7, 392), (11.2, -0.7, 0.28, 440), (22.5, 0.6, 0.55, 392)):
        for wait, length in ((0, 0.26), (0.55, 0.16), (0.78, 0.16), (1.2, 0.62)):
            t = seconds(length)
            hoo = sing((pitch * 0.94, pitch, pitch * 0.93), length) + noise(len(t), 300, 700) * np.sin(np.pi * t / length) * 0.12
            put(calls, (at + wait) * RATE, hoo, gain, pan)
    save("forest-night", wind(90, 480, -0.9, 0.3) * 0.2 + wind(500, 3000, -1, 0.2) * 0.05 + echo(singers, 0.25, 0.9, 7000) * 0.13
         + echo(calls, 0.9, 2.4, 1500) * 0.2, 0.5)


# --- Footsteps ---

def crunch(length, grains, low, high, falls):
    """Many small twigs and leaves that break one after another."""
    t = seconds(length)
    out = np.zeros(len(t) + RATE // 10)
    for at in np.sort(rng.beta(1.3, 3.0, grains)) * length * 0.75:
        piece = seconds(rng.uniform(0.004, 0.02))
        grain = noise(max(64, len(piece)), low, high)[:len(piece)] * np.exp(-piece * rng.uniform(150, 500))
        begin = int(at * RATE)
        out[begin:begin + len(piece)] += grain * rng.uniform(0.3, 1) * math.exp(-at * falls)
    return out[:len(t)]


def ends(sound, fade=0.02):
    """Starts and ends in silence."""
    t = np.arange(len(sound)) / RATE
    return sound * np.minimum(t / 0.001, 1) * np.clip((t[-1] - t) / fade, 0, 1)


def big_steps():
    """Heavy and slow. The knock in the middle is for speakers that can't play the low part."""
    for number, (pitch, knock) in enumerate(((43, 118), (40, 108), (46, 126)), 1):
        t = seconds(0.62)
        boom = np.sin(2 * np.pi * (pitch * t + 55 * (1 - np.exp(-t * 24)) / 24)) * np.exp(-t * 8.5)
        body = np.sin(2 * np.pi * (knock * t + 60 * (1 - np.exp(-t * 40)) / 40)) * np.exp(-t * 19)
        dirt = noise(len(t), 90, 650) * np.exp(-t * 17)
        # The ground answers a moment later.
        late = np.clip(t - 0.085, 0, None)
        answer = np.sin(2 * np.pi * 62 * late) * np.exp(-late * 15) * (t > 0.085)
        twigs = crunch(0.62, 34, 500, 3800, 5)
        save("bigfoot-step-%d" % number, ends(np.tanh((boom + body * 0.75 + dirt * 0.7 + answer * 0.35 + twigs * 0.45) * 1.3), 0.12), 0.8)


def small_steps():
    for number in range(1, 5):
        t = seconds(0.24)
        # The heel, then the rest of the foot.
        heel = noise(len(t), 110, 420) * np.exp(-t * 42)
        late = np.clip(t - 0.055 - 0.008 * number, 0, None)
        toe = noise(len(t), 200, 900) * np.exp(-late * 55) * (late > 0) * np.minimum(late / 0.004, 1)
        save("step-%d" % number, ends(heel * 0.9 + toe * 0.35 + crunch(0.24, 20 + 3 * number, 1100, 5200, 6) * 0.75), 0.6)
    t = seconds(0.4)
    thud = np.sin(2 * np.pi * (72 * t + 40 * (1 - np.exp(-t * 40)) / 40)) * np.exp(-t * 22)
    save("landing", ends(thud + noise(len(t), 120, 700) * np.exp(-t * 26) * 0.8 + crunch(0.4, 40, 900, 5000, 6) * 0.7), 0.75)


# --- The TV in the cabin ---

TV_BEAT = 16537         # samples, about 160 per minute
TV_LOOP = TV_BEAT * 32


def babble(length, pitch):
    """Somebody in a cartoon says something, but nobody can tell what."""
    t = seconds(length)
    voice = np.zeros(len(t))
    syllables = int(length / 0.14)
    for number in range(syllables):
        at = (t - number * 0.14) / 0.14
        inside = (at >= 0) & (at < 1)
        f = pitch * rng.uniform(0.85, 1.25) * (1 + 0.12 * np.sin(np.pi * at))
        turn = 2 * np.pi * np.cumsum(f * inside) / RATE
        mouth = rng.uniform(500, 1500)
        for n in range(1, 14):
            voice += np.sin(n * turn) * inside * np.clip(np.sin(np.pi * at), 0, 1) ** 0.6 / (1 + ((n * pitch - mouth) / 260) ** 2)
    return voice


def tv():
    show = np.zeros((TV_LOOP, 2))
    chords = [(48, (60, 64, 67)), (45, (60, 64, 69)), (50, (60, 65, 69)), (43, (59, 65, 67))] * 2
    for bar, (root, strings) in enumerate(chords):
        for beat in range(4):
            at = (bar * 4 + beat) * TV_BEAT
            if beat % 2 == 0:
                put(show, at, deep(root - 5 * (beat == 2), 0.35), 0.6)
            else:
                for string in strings:
                    put(show, at, pluck(string, 0.3, 0.9, 0.5), 0.4)
    tune = [79, 76, 72, 76, 81, 79, 76, 0, 77, 76, 74, 72, 74, 71, 67, 0]
    for number, note in enumerate(tune):
        if note:
            put(show, number * 2 * TV_BEAT, pluck(note + 12 * (number % 8 == 4), 0.6, 1.0, 0.8), 0.7)
    for at, length, pitch in ((2.2, 1.1, 210), (5.0, 0.8, 130), (6.1, 1.3, 230), (9.6, 1.2, 140)):
        put(show, at * RATE, babble(length, pitch), 0.16)
    # A small speaker in a wooden box.
    f = np.fft.rfftfreq(TV_LOOP, 1 / RATE)
    box = 1 / (1 + (260 / np.maximum(f, 1)) ** 4) / (1 + (f / 3400) ** 6)
    show = np.fft.irfft(np.fft.rfft(show.mean(1)) * box, TV_LOOP) + noise(TV_LOOP, 2000, 6000) * 0.012
    save("tv", np.tanh(show / np.abs(show).max() * 1.6), 0.6)
    t = seconds(0.32)
    click = noise(len(t), 900, 5200) * np.exp(-t * 190) + 0.5 * np.sin(2 * np.pi * 240 * t) * np.exp(-t * 60)
    # The tube wakes up.
    hum = (np.sin(2 * np.pi * 118 * t) + 0.5 * noise(len(t), 1500, 6000)) * np.clip((t - 0.05) / 0.05, 0, 1) * np.exp(-t * 14)
    save("tv-click", ends(click + hum * 0.4), 0.6)


# --- The dog and the distractions ---

def glide(points, length):
    """The phase of a voice that goes through these (second, hertz) points."""
    t = seconds(length)
    return 2 * np.pi * np.cumsum(np.interp(t, *zip(*points))) / RATE


def squeak():
    """A rubber toy: squeezed, and then the air goes back in."""
    length = 0.42
    t = seconds(length)
    way = glide([(0, 900), (0.05, 1750), (0.13, 2050), (0.17, 1500), (0.21, 1150), (0.30, 1500), (0.42, 1250)], length)
    way += 0.35 * np.sin(2 * np.pi * 46 * t)
    voice = sum(np.sin(way * n) / n ** 1.2 for n in range(1, 7))
    air = noise(len(t), 1500, 7000) * 0.25
    # Two breaths, and the second one is weaker.
    loud = np.interp(t, [0, 0.012, 0.14, 0.19, 0.22, 0.30, 0.42], [0, 1, 0.9, 0.05, 0.5, 0.45, 0])
    save("squeak", ends(np.tanh((voice + air) * 0.8) * loud), 0.7)


def bark():
    """One small and high bark. The game repeats it."""
    length = 0.24
    t = seconds(length)
    way = glide([(0, 420), (0.035, 880), (0.08, 760), (0.16, 430), (0.24, 330)], length)
    voice = sum(np.sin(way * n + n) * (0.35 + math.exp(-((n * 700 - 1500) / 900) ** 2)) / n ** 0.6 for n in range(1, 12))
    rough = 1 + 0.35 * np.sin(2 * np.pi * 95 * t)
    loud = np.interp(t, [0, 0.008, 0.07, 0.15, 0.24], [0, 1, 0.85, 0.25, 0])
    save("bark", ends(np.tanh((voice * rough * 0.4 + noise(len(t), 600, 4500) * 0.6) * 1.4) * loud), 0.8)


def slip():
    """A whistle that goes up with the feet, and the fall."""
    length = 0.95
    t = seconds(length)
    way = glide([(0, 420), (0.05, 520), (0.34, 1750), (0.42, 1500), (0.95, 1500)], length)
    whistle = (np.sin(way) + 0.25 * np.sin(2 * way)) * np.interp(t, [0, 0.02, 0.30, 0.42, 0.43], [0, 0.6, 0.55, 0, 0])
    late = np.clip(t - 0.47, 0, None)
    thud = np.sin(2 * np.pi * (64 * late + 50 * (1 - np.exp(-late * 40)) / 40)) * np.exp(-late * 13) * (late > 0)
    leaves = np.zeros(len(t))
    fall = crunch(0.42, 45, 700, 4200, 6)
    start = int(0.47 * RATE)
    leaves[start:start + len(fall)] = fall[:len(t) - start]
    save("slip", ends(whistle * 0.55 + thud * 1.1 + leaves * 0.5, 0.08), 0.8)


def rain():
    """Far away it is one soft hiss. Near, each drop hits a leaf of its own size."""
    count = RATE * 15
    drops = np.zeros((count, 2))
    for _ in range(2600):
        length = rng.uniform(0.012, 0.045)
        t = seconds(length)
        pitch = rng.uniform(500, 2600)
        drop = np.sin(2 * np.pi * pitch * t * (1 - 3 * t)) * 0.5 + noise(len(t), pitch, 7000)
        drop *= np.exp(-t * rng.uniform(110, 260)) * np.minimum(t / 0.001, 1) * np.minimum((length - t) / 0.002, 1)
        put(drops, rng.integers(count), drop, rng.uniform(0.15, 1) ** 3, rng.uniform(-1, 1))
    hiss = np.stack([noise(count, 450, 9000, -0.55) for _ in range(2)], axis=1)
    low = np.stack([noise(count, 90, 500, -0.6) for _ in range(2)], axis=1)
    save("rain", hiss * 0.22 + low * 0.10 + echo(drops, 0.15, 0.4, 5000) * 0.34, 0.6)


def munch():
    """A dog that eats something dry, in a hurry."""
    length = 1.9
    out = np.zeros(int(RATE * length))
    for i, at in enumerate((0.05, 0.36, 0.63, 0.95, 1.22, 1.55)):
        bite = crunch(0.2, 26 - 2 * i, 900, 5500, 9)
        t = seconds(0.2)[:len(bite)]
        bite = bite + noise(len(bite), 250, 900) * np.exp(-t * 30) * 0.5
        start = int(at * RATE)
        out[start:start + len(bite)] += bite * (1 - 0.08 * i)
    save("munch", ends(out, 0.05), 0.6)


# --- Check ---

LOOPS = ("music-calm", "music-calm-melody", "music-chase", "forest-day", "forest-night", "rain", "tv")


def check(name):
    with wave.open(os.path.join(OUT, name + ".wav")) as file:
        channels, count, rate = file.getnchannels(), file.getnframes(), file.getframerate()
        x = np.frombuffer(file.readframes(count), "<i2").reshape(-1, channels) / 32767
    peak, loud = np.abs(x).max(), 20 * math.log10(math.sqrt((x ** 2).mean()))
    words = "%-18s %d x %d Hz, %6.3f s, peak %.2f, %6.1f dB" % (name, channels, rate, count / rate, peak, loud)
    bad = peak >= 0.99 or rate != RATE
    if name in LOOPS:
        # How much the wave bends from sample to sample. A click bends more than anything around it.
        bend = np.abs(np.diff(np.vstack([x, x[:2]]), 2, axis=0)).max(1)
        seam, usual = bend[-2:].max(), np.percentile(bend, 99.9)
        # The same loudness on both sides, within what the music does by itself.
        words += ", seam %.4f of %.4f" % (seam, usual)
        bad |= seam > usual or count / rate > 30.01
    else:
        bad |= max(np.abs(x[0]).max(), np.abs(x[-1]).max()) > 0.01
    print(words + (", WRONG" if bad else ""))
    return not bad


MAKERS = {
    "music-calm": calm, "music-calm-melody": calm_melody, "music-chase": chase, "forest-day": day, "forest-night": night, "rain": rain,
    "bigfoot-step": big_steps, "step": small_steps, "tv": tv, "squeak": squeak, "bark": bark, "slip": slip, "munch": munch,
}

if __name__ == "__main__":
    for each in sys.argv[1:] or MAKERS:
        # Each one starts from the same numbers, so making one alone gives the same file.
        rng = np.random.default_rng(1974)
        MAKERS[each]()
    names = LOOPS + tuple("bigfoot-step-%d" % i for i in range(1, 4)) + tuple("step-%d" % i for i in range(1, 5)) \
        + ("landing", "tv-click", "squeak", "bark", "slip", "munch")
    if not all([check(name) for name in names]):
        sys.exit("Something is wrong with a sound")
