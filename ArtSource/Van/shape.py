"""The measures of the van, in meters, for its model (build_van.py) and its paint (paint_van.py). Coordinates are Unity's: x is right,
y is up and the front looks to +z. The ground is at 0."""

LENGTH = (-2.55, 2.95)
WHEELS, AXLE, TIRE = (2.08, -1.48), .39, .39
ARCH = .50
# The outline from the side, as (z, y), from the lower front corner up and back.
OUTLINE = [(2.80, .42), (2.88, .60), (2.90, .78), (2.90, 1.02), (2.87, 1.13), (2.78, 1.21), (2.52, 1.30), (2.26, 1.375), (2.10, 1.43), (1.88, 1.73), (1.64, 2.05),
           (1.50, 2.16), (1.20, 2.225), (.40, 2.25), (-.80, 2.245), (-1.90, 2.215), (-2.30, 2.16), (-2.47, 2.04), (-2.52, 1.70), (-2.55, 1.10), (-2.55, .70), (-2.50, .42)]
ROUND = .15                 # the radius of its long edges

# The paint: where the four pictures of the texture start, and its pixels in a meter.
SCALE = 355
STARTS = {"side": (-2.72, .36), "top": (-2.72, -.02), "front": (-1.065, .36), "back": (-1.065, .36)}
STRIPE = .052
BEND = (-1.66, 1.72, .56)   # the ribbons turn up around this place: z, y and the radius of the first one
STRIPES_FROM = 2.66
SUN = (-.98, 1.62)
WALKER = (-.22, 1.205, .56)     # the middle and the ground of Bigfoot, and his size

# The windows and doors. From the side (z, y), or from the front (x, y).
DOOR = [(1.02, .56), (1.60, .56), (1.66, .80), (1.98, 1.02), (1.99, 1.40), (1.60, 2.02), (1.02, 2.02)]
CARGO = [(-.62, .56), (.94, .56), (.94, 2.02), (-.62, 2.02)]
SIDE_WINDOW = [(1.10, 1.46), (1.86, 1.46), (1.83, 1.53), (1.57, 1.90), (1.52, 1.94), (1.13, 1.94), (1.10, 1.91)]
VENT = 1.60
PORTHOLE = [(-2.02, 1.50), (-1.80, 1.50), (-1.74, 1.56), (-1.74, 1.84), (-1.80, 1.90), (-1.96, 1.90), (-2.04, 1.84), (-2.08, 1.56)]
WINDSHIELD = [(-.84, 1.50), (-.80, 1.46), (.80, 1.46), (.84, 1.50), (.76, 1.98), (.71, 2.02), (-.71, 2.02), (-.76, 1.98)]
GRILLE = [(-.93, .70), (.93, .70), (.93, 1.07), (-.93, 1.07)]
BACK_WINDOWS = [[(s * .10, 1.48), (s * .66, 1.48), (s * .70, 1.52), (s * .67, 1.90), (s * .63, 1.94), (s * .10, 1.94)] for s in (-1, 1)]


def half_width(y):
    """The sides are widest at the door handles and lean in above."""
    low = ((.36, .95), (.60, .99), (.95, 1.005), (1.25, .995), (1.55, .955), (2.05, .875), (2.30, .84))
    for (a, x), (b, w) in zip(low, low[1:]):
        if y <= b:
            return x + (w - x) * max(y - a, 0) / (b - a)
    return low[-1][1]


def place_uv(name, a, b):
    """Meters to a place on the texture."""
    from sheets import VAN, VAN_SIZE
    x, y, wide, tall = VAN[name]
    from_a, from_b = STARTS[name]
    return (x + min(max((a - from_a) * SCALE, 1), wide - 1)) / VAN_SIZE, (y + min(max((b - from_b) * SCALE, 1), tall - 1)) / VAN_SIZE
