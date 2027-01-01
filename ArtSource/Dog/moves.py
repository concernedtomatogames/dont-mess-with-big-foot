"""How Bigfoot's dog moves: every clip is a function that tells where its body, its head, its tail and its four paws are at a moment.
rig_dog.py turns that into keys. Coordinates are Blender's: the dog looks at -y, +x is its left and z is up, in meters. Angles are in
degrees: a positive pitch lowers the nose and a positive yaw turns it to its left.
"""
import math

TAU = 2 * math.pi
FPS = 30
# The part of a stride that a paw is on the ground. The dog is small and fast, so it flies most of the time.
TROT, RUN = .30, .21
# How far it gets with each stride, in meters, so that its paws don't slide.
STRIDES = {"Trot": .195 / TROT, "Run": .265 / RUN}


def wave(t, turns=1, shift=0.0):
    return math.sin(TAU * (t * turns + shift))


def smooth(a, b, t):
    t = min(max((t - a) / (b - a), 0), 1)
    return t * t * (3 - 2 * t)


def bump(a, b, t):
    """Up and down again between two moments."""
    return math.sin(math.pi * min(max((t - a) / (b - a), 0), 1))


class Pose:
    def __init__(self):
        self.hips = [0.0, 0.0, 0.0]         # where the whole body goes
        self.turn = {}                      # bone: (pitch, roll, yaw), added to its parent's
        self.paws = {leg: [0.0, 0.0, 0.0, 0.0] for leg in ("FrontL", "FrontR", "BackL", "BackR")}    # x, y and z from where it stands, and pitch

    def tail(self, wag=0.0, lift=0.0, late=0.0):
        """wag goes from side to side. late bends the tip against it, like a whip."""
        self.turn["Tail1"] = (-lift, 0, wag)
        self.turn["Tail2"] = (-lift * .5, 0, wag * .6 - late)
        self.turn["Tail3"] = (-lift * .3, 0, wag * .3 - late)
        self.turn["Tail4"] = (0, 0, -late)

    def ears(self, left, right=None):
        """Positive angles raise them."""
        self.turn["EarL"] = (0, -left, 0)
        self.turn["EarR"] = (0, left if right is None else right, 0)


def step(phase, long, high, ground):
    """A paw that pushes the ground back for a part of the time, and then flies forward: y, z and pitch."""
    phase %= 1
    if phase < ground:
        t = phase / ground
        return long * (t - .5), 0.0, 22 * smooth(.72, 1, t)
    t = (phase - ground) / (1 - ground)
    return long * (.5 - smooth(0, 1, t)), high * math.sin(math.pi * t) ** .9, 22 * (1 - smooth(0, .25, t)) + 40 * bump(.05, .75, t) - 16 * bump(.6, 1.0, t)


def idle(t):
    """It looks around and waits for something to happen."""
    p = Pose()
    breath = wave(t, 3)
    look = smooth(.10, .20, t) - smooth(.42, .52, t)
    other = smooth(.55, .63, t) - smooth(.84, .94, t)
    p.hips = [.004 * wave(t), 0, -.002 + .0018 * breath]
    p.turn["Spine"] = (.6 * breath, 0, 0)
    p.turn["Chest"] = (-1.0 * breath, 0, 2 * look - 2 * other)
    p.turn["Neck"] = (1.2 * breath - 3 * look, 0, 12 * look - 10 * other)
    p.turn["Head"] = (-2 * look + 4 * other, 9 * other, 16 * look - 12 * other)
    p.tail(13 * wave(t, 4), 3 * breath, 7 * wave(t, 4, -.15))
    twitch = bump(.30, .33, t) + bump(.345, .375, t)
    p.ears(2 * breath + 14 * twitch, 2 * breath + 12 * bump(.70, .73, t))
    return p


def trot(t):
    """Two legs at a time, the ones that are across from each other."""
    p = Pose()
    for leg, shift in (("FrontL", 0), ("BackR", .03), ("FrontR", .5), ("BackL", .53)):
        long = .200 if leg.startswith("Front") else .190
        y, z, pitch = step(t + shift, long, .070 if leg.startswith("Front") else .060, TROT)
        p.paws[leg] = [0, y, z, pitch]
    p.hips = [.006 * wave(t, 1, .1), 0, -.016 + .013 * wave(t, 2, .30)]
    p.turn["Hips"] = (1.5 * wave(t, 2, .1), 3.5 * wave(t, 1, .05), 4 * wave(t, 1, .25))
    p.turn["Spine"] = (0, -2 * wave(t, 1, .05), -4 * wave(t, 1, .25))
    p.turn["Chest"] = (-1.5 * wave(t, 2, .15), -3 * wave(t, 1, .05), -3 * wave(t, 1, .25))
    p.turn["Neck"] = (3 * wave(t, 2, .45), 0, 2 * wave(t, 1, .25))
    p.turn["Head"] = (-2.5 * wave(t, 2, .35), 0, 1 * wave(t, 1, .25))
    p.tail(15 * wave(t, 1), 6 + 5 * wave(t, 2, .6), 9 * wave(t, 1, -.2))
    p.ears(9 * wave(t, 2, .65))
    return p


def run(t):
    """A gallop like a rubber band: it stretches in the air and folds under itself."""
    p = Pose()
    for leg, shift in (("FrontL", .02), ("FrontR", -.07), ("BackL", .56), ("BackR", .48)):
        y, z, pitch = step(t + shift, .265, .085, RUN)
        p.paws[leg] = [0, y - (.025 if leg.startswith("Front") else -.005), z, pitch]
    fold = wave(t, 1, .36)
    p.hips = [0, .012 * wave(t, 1, .1), -.032 + .024 * wave(t, 2, .36)]
    p.turn["Hips"] = (-13 * fold + 4 * wave(t, 1, .1), 0, 0)
    p.turn["Spine"] = (12 * fold, 0, 0)
    p.turn["Chest"] = (11 * fold - 7 * wave(t, 1, .1), 0, 0)
    p.turn["Neck"] = (16 - 8 * fold, 0, 0)
    p.turn["Head"] = (-12 - 3 * fold, 0, 0)
    p.turn["Jaw"] = (9 + 3 * wave(t, 2), 0, 0)
    p.tail(9 * wave(t, 1), -28 + 14 * wave(t, 1, .55), 6 * wave(t, 1, -.2))
    p.ears(-24 + 20 * wave(t, 1, .62))
    return p


def bark(t):
    """One bark. All of it takes part."""
    p = Pose()
    ready, out = smooth(0, .22, t) - smooth(.24, .36, t), bump(.24, .74, t)
    p.hips = [0, .018 * ready - .020 * out, -.020 * ready + .020 * bump(.26, .60, t)]
    p.turn["Hips"] = (-3 * out, 0, 0)
    p.turn["Chest"] = (6 * ready - 9 * out, 0, 0)
    p.turn["Neck"] = (14 * ready - 15 * out, 0, 0)
    p.turn["Head"] = (8 * ready - 14 * out, 0, 0)
    p.turn["Jaw"] = (30 * bump(.25, .66, t), 0, 0)
    for leg in ("FrontL", "FrontR"):
        p.paws[leg] = [0, -.016 * out, .036 * bump(.28, .60, t), 10 * out]
    p.tail(0, 10 * out, 0)
    p.ears(-16 * ready + 22 * out)
    return p


def wait(t):
    """Somebody big and hairy comes to pet it. It can't stand still."""
    p = Pose()
    beat = wave(t, 3)
    p.hips = [.016 * beat, .010, -.018 + .004 * wave(t, 6)]
    p.turn["Hips"] = (-4, 3 * beat, 13 * beat)
    p.turn["Spine"] = (0, 0, -11 * beat)
    p.turn["Chest"] = (-3, 0, -6 * beat)
    p.turn["Neck"] = (-7, 0, 5 * beat)
    p.turn["Head"] = (-9, 5 * wave(t, 1), 3 * beat)
    p.turn["Jaw"] = (12 + 3 * wave(t, 6), 0, 0)
    for leg, shift in (("FrontL", 0), ("FrontR", .5)):
        # It taps with its front paws.
        up = max(wave(t, 2, shift), 0)
        p.paws[leg] = [0, -.006 * up, .030 * up, 18 * up]
    p.tail(34 * wave(t, 3, -.06), 8, 18 * wave(t, 3, -.25))
    p.ears(-10 + 5 * wave(t, 6))
    return p


def eat(t):
    """Head down. Nothing else matters now."""
    p = Pose()
    chew = wave(t, 4)
    p.hips = [0, .020, -.014]
    p.turn["Hips"] = (7, 0, 0)
    p.turn["Spine"] = (7, 0, 0)
    p.turn["Chest"] = (18, 0, 2 * wave(t, 1))
    p.turn["Neck"] = (48 + 3 * chew, 0, 4 * wave(t, 1))
    p.turn["Head"] = (2 - 4 * chew, 5 * wave(t, 2), 3 * wave(t, 1))
    p.turn["Jaw"] = (9 + 9 * wave(t, 4, .3), 0, 0)
    for leg, x in (("FrontL", .016), ("FrontR", -.016)):
        p.paws[leg] = [x, -.030, 0, 0]
    p.tail(20 * wave(t, 2), 10, 11 * wave(t, 2, -.2))
    p.ears(-18 + 4 * chew)
    return p


def play(t):
    """Chest down, tail up, and then it jumps on the toy with both paws. Twice a clip."""
    p = Pose()
    t2 = t * 2 % 1
    bow = smooth(0, .18, t2) - smooth(.48, .60, t2)
    jump = bump(.52, .84, t2)
    land = bump(.80, 1.0, t2)
    wiggle = wave(t, 8) * bow
    p.hips = [.014 * wiggle, .030 * bow - .035 * jump, .010 * bow + .085 * jump - .020 * land]
    p.turn["Hips"] = (17 * bow - 15 * jump + 6 * land, 0, 9 * wiggle)
    p.turn["Spine"] = (9 * bow, 0, -8 * wiggle)
    p.turn["Chest"] = (7 * bow + 5 * land, 0, -4 * wiggle)
    p.turn["Neck"] = (-24 * bow + 10 * jump + 20 * land, 0, 3 * wiggle)
    p.turn["Head"] = (-9 * bow + 8 * jump + 12 * land, 9 * bow * (1 if t < .5 else -1), 0)
    p.turn["Jaw"] = (14 * bow + 18 * jump, 0, 0)
    for leg, x in (("FrontL", .014), ("FrontR", -.014)):
        p.paws[leg] = [x * bow, -.085 * bow - .050 * jump - .02 * land, .165 * jump, -20 * jump]
    for leg in ("BackL", "BackR"):
        p.paws[leg] = [0, -.010 * jump, .055 * bump(.56, .84, t2), 28 * bump(.54, .80, t2)]
    p.tail(30 * wave(t, 8) * (.35 + .65 * bow), 14 * bow - 10 * jump, 15 * wave(t, 8, -.2) * bow)
    p.ears(-8 * bow + 26 * jump - 12 * land)
    return p


def petted(t):
    """It leans on the big hand, and one of its back legs scratches the air by itself."""
    p = Pose()
    lean = .5 - .5 * math.cos(TAU * t)
    kick = smooth(.18, .28, t) - smooth(.78, .90, t)
    p.hips = [-.010 - .008 * lean, .012, -.032]
    p.turn["Hips"] = (-5, 5 * lean, 3 * wave(t, 2))
    p.turn["Spine"] = (-2, 3 * lean, 0)
    p.turn["Chest"] = (0, 4 * lean, -3 * wave(t, 2))
    p.turn["Neck"] = (-13 - 5 * lean, 8 * lean, 0)
    p.turn["Head"] = (-10 - 6 * lean, 12 * lean, 5 * wave(t, 1))
    p.turn["Jaw"] = (13 + 3 * wave(t, 8), 0, 0)
    beat = wave(t, 11)
    p.paws["BackL"] = [.022 * kick, (-.045 + .022 * beat) * kick, (.072 + .022 * beat) * kick, (30 + 10 * beat) * kick]
    p.tail(17 * wave(t, 4), 6, 10 * wave(t, 4, -.2))
    p.ears(-20 - 5 * lean)
    return p


# The name, the function, its frames and if it goes on forever.
CLIPS = (("Idle", idle, 120, True), ("Trot", trot, 20, True), ("Run", run, 20, True), ("Bark", bark, 14, False), ("Wait", wait, 30, True), ("Eat", eat, 36, True),
         ("Play", play, 60, True), ("Petted", petted, 72, True))
GAP = 6     # frames between two clips on the timeline
