"""Makes everything that the photographers can wear. Each .blend has one thing, cut once for each of the characters, like
Scarf_Explorer: a single mesh on their skeleton, so it moves with them. The cloth lies on what they really wear, the hats leave room
for their hair, and the gloves are their own hands, a little bigger.

Run headless from the repository root, after paint_things.py and paint_clothes.py:
  blender -b --factory-startup -P ArtSource/Outfits/build_outfits.py -- [NAME ...] [--force] [--render FOLDER]

It never replaces a file that it already made unless --force says so, because they are meant to be edited by hand. A new character
only needs its name in CHARACTERS.
"""
import functools
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE]
import outfits  # noqa: E402
import looks  # noqa: E402
import sheets  # noqa: E402
from kit import Kit, clamp, smooth, to_blender  # noqa: E402
from things import AHEAD, THINGS, UP, sheet  # noqa: E402

FOLDER = os.path.abspath(os.path.join(HERE, "..", "..", "Assets", "Meshes", "Characters", "Photographer"))
CHARACTERS = ("Adventurer", "Birdwatcher", "DiscoChampion", "Explorer", "Painter", "Rocker")
AWAY = .011         # how far the apron is from the clothes
HATS = {"FeltHat": outfits.felt_hat, "StrawHat": outfits.straw_hat, "Beanie": outfits.beanie, "BucketHat": outfits.bucket_hat}
# How high each hat sits. Lower would push the hair of this character through it.
HIGH = {"FeltHat": 1.640, "StrawHat": 1.640, "Beanie": 1.622, "BucketHat": 1.632}
HIGHER = {"Birdwatcher": {"Beanie": -.008}, "DiscoChampion": {"Beanie": -.030, "FeltHat": -.012, "StrawHat": -.012, "BucketHat": -.012},
          "Explorer": {"Beanie": -.030, "FeltHat": -.014, "StrawHat": -.014, "BucketHat": -.014},
          "Painter": {"Beanie": -.030, "FeltHat": -.014, "StrawHat": -.014, "BucketHat": -.014},
          "Rocker": {"Beanie": -.030, "FeltHat": -.014, "StrawHat": -.014, "BucketHat": -.014}}


def unity(p):
    return Vector((-p[0], p[2], -p[1]))


def islands(mesh):
    """The separate pieces of a model, as sets of points."""
    parent, places = list(range(len(mesh.vertices))), {}

    def root(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for v in mesh.vertices:
        same = places.setdefault(tuple(round(c, 5) for c in v.co), v.index)
        parent[root(v.index)] = root(same)
    for e in mesh.edges:
        parent[root(e.vertices[0])] = root(e.vertices[1])
    found = {}
    for v in mesh.vertices:
        found.setdefault(root(v.index), set()).add(v.index)
    return list(found.values())


class Body:
    """One of the characters, to dress them."""

    def __init__(self, name):
        self.name = name
        self.mesh = bpy.data.objects[name + "_LOD0"]
        data = self.mesh.data
        points = [unity(v.co) for v in data.vertices]
        self.feather, loose, braid, hanging = None, set(), set(), set()
        head = self.group("Part_Head")
        for piece in islands(data):
            low, top = (Vector([f(points[i][a] for i in piece) for a in range(3)]) for f in (min, max))
            # What hangs in front of the chest stays over the cloth: the binoculars, and a braid.
            if low.z > .115 and top.y < 1.0 and low.y > .8:
                loose |= piece
            # All of the braid, and not only its end. What is inside it starts behind the ear.
            if low.x < (-.07 if low.z > .07 else -.15) and top.x < -.03 and .8 < low.y < 1.3 and top.y < 1.4:
                braid |= piece
            # Hair down to the shoulders: the scarf and the strap of the apron go under it.
            if low.y < 1.235 and top.y > 1.25 and piece <= head:
                hanging |= piece
            # What sticks out of a leg, like a brush. An apron that went around it would look like a tent.
            if .3 < low.y and top.y < .75 and min(abs(low.x), abs(top.x)) > .09:
                loose |= piece
            if low.x < -.27 and low.y > 1.5:
                self.feather = math.atan2((low.z + top.z) / 2, (low.x + top.x) / 2)
                loose |= piece
        of_body = self.group("Part_Body", "Part_Leg_L", "Part_Leg_R") - loose - braid
        self.tree = BVHTree.FromPolygons(points, [tuple(f.vertices) for f in data.polygons if all(i in of_body for i in f.vertices)])
        everything = set(range(len(points))) - loose - self.group("Part_Arm_L", "Part_Arm_R", "Part_Hand_L", "Part_Hand_R")
        below = {i for i in everything - hanging if points[i].y < 1.30}
        self.neck = BVHTree.FromPolygons(points, [tuple(f.vertices) for f in data.polygons if all(i in below for i in f.vertices)])
        self.braid = braid
        # The strap of the apron goes under the braid, and the scarf goes around it.
        bare = below - braid
        self.strap = BVHTree.FromPolygons(points, [tuple(f.vertices) for f in data.polygons if all(i in bare for i in f.vertices)])
        self.near_body = self.places(of_body)
        # Some hair gets flat under a hat.
        keys = data.shape_keys.key_blocks
        flat = [unity(one.co) for one in keys["UnderHat"].data] if "UnderHat" in keys else points
        self.hair = [flat[i] for i in head - loose if flat[i].y > 1.5]

    def places(self, which):
        """To find the points near a place, out of some of them."""
        tree = KDTree(len(which))
        for index in which:
            tree.insert(unity(self.mesh.data.vertices[index].co), index)
        tree.balance()
        return tree

    def moved_like(self, p, tree=None):
        """The bones that move the clothes of the character right under a point."""
        total = {}
        for _, index, far in (tree or self.near_body).find_n(p, 6):
            for name, w in self.weights(index, self.mesh).items():
                total[name] = total.get(name, 0) + w / (far + .004)
        whole = sum(total.values())
        return {name: w / whole for name, w in total.items() if w > .01 * whole}

    def group(self, *names):
        part = {g.index for g in self.mesh.vertex_groups if g.name in names}
        return {v.index for v in self.mesh.data.vertices if any(g.group in part and g.weight > .5 for g in v.groups)}

    @functools.lru_cache(maxsize=None)
    def far(self, angle, y, neck=False):
        way = Vector((-math.sin(angle), 0, math.cos(angle)))
        hit = {False: self.tree, True: self.neck, "strap": self.strap}[neck].ray_cast(Vector((0, y, 0)) + way, -way, 1)[0]
        return Vector((hit.x, 0, hit.z)).length if hit else None

    def around(self, angle, y, away=AWAY, neck=False, least=.0, soft=1.0):
        """The surface of the clothes at a height. The angle 0 is in front and grows to their left. Cloth goes from one fold to the
        next, so it is the widest place near there."""
        found = [self.far(round(angle + a * soft, 4), round(y + b * soft, 4), neck) for a in (-.14, -.07, 0, .07, .14) for b in (-.025, 0, .025)]
        far = max([one for one in found if one] or [.14])
        return Vector((-math.sin(angle), 0, math.cos(angle))) * (max(far, least) + away) + UP * y

    def weights(self, index, mesh):
        names = {g.index: g.name for g in mesh.vertex_groups}
        return {names[g.group]: g.weight for g in mesh.data.vertices[index].groups if not names[g.group].startswith("Part_") and g.weight > .001}


def size_of(name, body):
    """The smallest size of a hat that hides all the hair above its edge: across, high, and how far from the middle of the head."""
    kit = Kit()
    HATS[name](kit)
    points = [unity(p) for p in kit.part.points]
    # Without the disc that closes it from below.
    tree = BVHTree.FromPolygons(points, [f for f in kit.part.faces if all((points[i] - UP * .03).length > .010 for i in f)])
    lean = Matrix.Rotation(-outfits.LEAN, 3, "X")
    base = Vector((0, HIGH[name] + HIGHER.get(body.name, {}).get(name, 0), .006))
    hair = [lean @ (p - base) for p in body.hair]
    # The brim comes down from the edge, so a lock right below it would come out on top.
    hair = [Vector((p.x, max(p.y, .016), p.z)) for p in hair if p.y > -.010]

    def width(high, x, z):
        """How wide it has to be, or none if the hair goes through the top."""
        wide = .9
        for p in hair:
            y, out = p.y / high, Vector((p.x - x, 0, p.z - z))
            if out.length < .02:
                hit = tree.ray_cast(Vector((out.x, .04, out.z)), UP)[3]
                if hit is None or y > .036 + hit:
                    return None
                continue
            hit = tree.ray_cast(Vector((0, y, 0)), out.normalized())[3]
            if hit is None:
                return None
            wide = max(wide, (out.length + .003) / hit)
        return wide
    best = None
    for high in (1, 1.06, 1.12, 1.2, 1.3):
        for x in (-.012, 0, .012):
            for z in (-.022, -.011, 0, .011):
                wide = width(high, x, z)
                cost = wide and wide * wide * high * (1 + 3 * (abs(x) + abs(z)))
                if wide and (best is None or cost < best[0]):
                    best = cost, wide, high, x, z
    if best:
        _, wide, high, x, z = best
        print("SIZE", name, body.name, "%.2f %.2f %.3f %.3f" % (wide, high, x, z))
        return wide, high, base + lean.transposed() @ Vector((x, 0, z))
    raise SystemExit("No size of " + name + " fits " + body.name)


def hanging(body, p):
    """The bones that move a piece of cloth in front of or behind the body: those of what is under it, but between the legs it
    follows a little of each. So it lies on the thighs of somebody who sits."""
    weights = body.moved_like(p)
    leg = sum(w for name, w in weights.items() if "Leg" in name)
    left = smooth(.09, -.09, p.x)
    weights = {name: w for name, w in weights.items() if "Leg" not in name}
    weights["LeftUpLeg"], weights["RightUpLeg"] = leg * left, leg * (1 - left)
    return {name: w for name, w in weights.items() if w > .001}


def apron(kit, body):
    # The bib, and the skirt that hangs from his belt.
    rows = []
    for y, half in ((1.045, .50), (.97, .62), (.88, .78), (.79, .95), (.70, 1.15)):
        rows.append([body.around(half * t, y, AWAY + .004) for t in (-1, -.6, -.2, .2, .6, 1)])
    sheet(kit, rows[::-1], ("canvas", 0, 1, .45, 1), AHEAD, ("canvas", .1, .9, .5, .9))
    rows = []
    for y, more in ((.700, .002), (.60, .005), (.49, .010), (.37, .016)):
        line = []
        for t in (-1, -.66, -.33, 0, .33, .66, 1):
            angle = 1.35 * t
            # Out over the widest place above, like cloth does.
            p = max((body.around(angle, high, 0) for high in (.58, .62, .66, .70)), key=lambda q: Vector((q.x, 0, q.z)).length)
            way = Vector((-math.sin(angle), 0, math.cos(angle)))
            fold = .006 * math.cos(t * 9.4) * smooth(.66, .40, y)
            line.append(Vector((p.x, y + .030 * t * t * smooth(.70, .37, y), p.z)) + way * (AWAY + more + fold))
        rows.append(line)
    sheet(kit, rows[::-1], ("canvas", 0, 1, 0, .5), AHEAD, ("canvas", .1, .9, .1, .45))
    # The pocket on his belly, where he keeps a carrot and a small shovel.
    rows = []
    for y, more in ((.60, .034), (.67, .030), (.735, .040)):
        line = []
        for t in (-1, -.5, 0, .5, 1):
            angle = .62 * t
            edge = 1 if abs(t) < 1 else .35
            line.append(body.around(angle, max(y, .625), AWAY + more * edge))
            line[-1].y = y
        rows.append(line)
    sheet(kit, rows, ("leather", 0, 1, 0, 1), AHEAD, ("leather", .2, .8, .2, .8))
    root = body.around(-.22, .72, AWAY + .022)
    kit.lathe([(.002, -.07), (.013, -.01), (.018, .030), (.012, .044), (0, .046)], root, (.12, 1, .10), 6, ("carrot", 0, 1, 0, 1))
    for k, (x, z) in enumerate(((-.03, .0), (.02, .02), (.0, -.02))):
        top = root + Vector((.006, .042, .004))
        sheet(kit, [[top - Vector((.005, 0, 0)), top + Vector((.005, 0, 0))], [top + Vector((x * .6 - .012, .030, z * .6)), top + Vector((x * .6 + .012, .030, z * .6))],
                    [top + Vector((x - .003, .062, z)), top + Vector((x + .003, .062, z))]], ("leafLight", 0, 1, 0, 1), AHEAD, ("leaf", 0, 1, 0, 1))
    root = body.around(.24, .74, AWAY + .022)
    kit.tube([root - UP * .03, root + Vector((-.006, .035, .004)), root + Vector((-.010, .075, .006))], [.008, .010, .012], ("cardboard", 0, 1, 0, .3), sides=6)
    # The belt, with a bow behind, and the straps that go under his collar.
    count = 24
    belt = [[body.around(2 * math.pi * k / count, y, AWAY - .002 + (.004 if abs(k - count / 2) > 5 else 0), soft=.35) for k in range(count + 1)] for y in (.685, .715)]
    sheet(kit, belt, ("leather", .15, .85, .15, .5), body.around(math.pi, .7) - Vector((0, .7, 0)))
    knot = body.around(math.pi, .70, AWAY + .004, soft=.35)
    for side in (-1, 1):
        for end, wide in (((side * .070, .020, -.006), .020), ((side * .035, -.095, -.004), .013)):
            tip = knot + Vector(end)
            middle = knot.lerp(tip, .55) + Vector((0, .012 if end[1] > 0 else 0, -.008))
            up = (tip - knot).cross(AHEAD).normalized()
            sheet(kit, [[p - up * w, p + up * w] for p, w in ((knot, .005), (middle, wide), (tip, wide * .8))], ("canvas", .2, .5, .3, .7), -AHEAD, ("canvas", .2, .5, .3, .7))
    # One strap from corner to corner, over the collar and around the neck.
    path = [(.43, 1.035), (.52, 1.075), (.68, 1.115), (.95, 1.150), (1.4, 1.178), (1.95, 1.192), (2.55, 1.197), (math.pi, 1.198)]
    path += [(2 * math.pi - a, y) for a, y in path[-2::-1]]
    rows = []
    for a, y in path:
        # Flat under a braid.
        p = body.around(a, y, AWAY + (-.007 if body.braid and .5 < a < 1.7 else .003), "strap", .066, .5)
        way = Vector((p.x, 0, p.z)).normalized()
        # On the shoulders it lies flat, and behind the neck it stands.
        up = (UP - way * .35).normalized() if y > 1.13 else Vector((math.cos(a), 0, 0)).normalized()
        rows.append([p - up * .013, p + up * .013])
    for k in range(len(rows) // 2, len(rows)):
        if rows[k][0].y == rows[k][1].y:
            rows[k].reverse()
    for a, b in zip(rows, rows[1:]):
        out = ((a[0] + b[1]) / 2)
        sheet(kit, [a, b], ("canvas", .2, .5, .2, .6), Vector((out.x, .05, out.z)), ("canvas", .2, .5, .2, .6))


def strip(kit, rows, turns, out, both=True):
    """A long piece of knitted cloth through rows of points. Its paint goes forth and back `turns` times, so it has no seam."""
    count, wide = len(rows), len(rows[0])
    closed = (rows[0][0] - rows[-1][0]).length < 1e-6
    for side in (1, -1) if both else (1,):
        made = []
        for i, row in enumerate(rows):
            line = []
            for j, p in enumerate(row):
                after = rows[i + 1] if i + 1 < count else (rows[1] if closed else row)
                before = rows[i - 1] if i else (rows[-2] if closed else row)
                normal = (after[j] - before[j]).cross(row[min(j + 1, wide - 1)] - row[max(j - 1, 0)]).normalized()
                normal = normal if normal.dot(out(i)) > 0 else -normal
                u = abs((i / (count - 1) * turns + 1) % 2 - 1)
                # The side that nobody looks at is flat, and the other one is round.
                place = p if side > 0 or j in (0, wide - 1) else row[0].lerp(row[-1], j / (wide - 1))
                line.append((kit.vertex(place, normal * side), sheets.patch_uv("stripes", u, j / (wide - 1))))
            made.append(line)
        for i in range(count - 1):
            for j in range(wide - 1):
                ring = [made[i][j], made[i][j + 1], made[i + 1][j + 1], made[i + 1][j]]
                kit.face([one[0] for one in ring], [one[1] for one in ring], "Autumn_Clothes")


def scarf(kit, body, weights):
    """Twice around the neck, and its ends hang far down, one in front and one behind. Somebody's grandmother didn't know when to stop."""
    def dress(start, bones):
        for k in range(start, len(kit.part.points)):
            weights[k] = bones(unity(kit.part.points[k]))

    start, count = len(kit.part.points), 24
    for loop, (y, lean, more, phase) in enumerate(((1.158, .018, .012, .0), (1.196, -.014, .002, 1.9))):
        rows = []
        for k in range(count + 1):
            angle = 2 * math.pi * (k % count) / count
            high = y + lean * math.cos(angle + phase) - .012 * math.cos(angle)
            root = body.around(angle, high, more, True, .074)
            way = Vector((root.x, 0, root.z)).normalized()
            wave = .004 * math.cos(angle * 5 + phase)
            rows.append([root + way * (r + wave) + UP * h for r, h in ((.000, -.032), (.022, -.024), (.034, .0), (.024, .024), (-.004, .032))])
        strip(kit, rows, 4, lambda i, rows=rows: rows[i][2] - Vector((0, rows[i][2].y, 0)), both=False)
    dress(start, lambda p: {"Spine2": .7, "Neck": .3})

    for side, x, bottom, turn in ((1, .070, .700, -.05), (-1, .045, .760, .04)):
        start, rows, steps, far = len(kit.part.points), [], 10, 0.0
        half = .040
        for k in range(steps + 1):
            t = k / steps
            y = 1.165 + (bottom - 1.165) * t
            middle = x + turn * t
            line = []
            for j in range(5):
                across = middle + half * (j / 2 - 1)
                angle = math.atan2(-across, .12 * side)
                line.append(body.around(angle, y, .010, y > 1.05))
            # It hangs straight down from the widest place, a little nearer with every centimeter.
            front = max(abs(p.z) for p in line)
            far = max(front, far - (.006 if side > 0 else .012))
            round_ = (.0, .009, .012, .009, .0)
            rows.append([Vector((middle + half * (j / 2 - 1), y + .004 * (j - 2) * side, side * (max(abs(p.z), far - .012) + round_[j] + .020 * max(0, 1 - 6 * t))))
                         for j, p in enumerate(line)])
        strip(kit, rows, 1, lambda i, side=side: AHEAD * side)
        end = rows[-1]
        for j in range(6):
            # The fringe.
            a, b = end[0].lerp(end[-1], (j + .08) / 6), end[0].lerp(end[-1], (j + .92) / 6)
            tip = (a + b) / 2 + Vector((.006 * math.cos(j * 2.3), -.050 - .008 * math.cos(j * 4.1), .003 * side))
            rows_ = [[a, b], [a.lerp(tip, .6), b.lerp(tip, .6)], [tip - Vector((.002, 0, 0)), tip + Vector((.002, 0, 0))]]
            sheet(kit, rows_, ("tuft", .1 * j, .1 * j + .2, 1, 0), AHEAD * side, ("tuft", .1 * j, .1 * j + .2, 1, 0), "Autumn_Clothes")
        dress(start, lambda p: {"Spine2": 1.0} if p.y > 1.1 else {k: w for k, w in body.moved_like(p).items() if "Leg" not in k and "Arm" not in k} or {"Hips": 1.0})


def gloves(kit, body, weights):
    """Their own hands, 4 mm bigger, and a cuff over the sleeve. The game doesn't draw the hands inside, so there can't be holes."""
    mesh = body.mesh
    for side, name, arm in ((1, "Part_Hand_R", "Part_Arm_R"), (-1, "Part_Hand_L", "Part_Arm_L")):
        own, made = body.group(name), {}
        elbow, hand = Vector((side * .268, .895, -.012)), Vector((side * .372, .745, .010))
        way = (elbow - hand).normalized()
        root = hand - way * .050

        def point(index):
            if index not in made:
                v = mesh.data.vertices[index]
                p, n = unity(v.co), unity(v.normal)
                weights[len(kit.part.points)] = body.weights(index, mesh)
                high = (p - root).dot(way)
                # Narrow where the cuff is, so that it stays inside when the wrist bends.
                place = p + n * .004 if high < -.016 else root + way * high + (p - root - way * high) * .5
                made[index] = (kit.vertex(place, n), p)
            return made[index]
        for f in mesh.data.polygons:
            if all(i in own for i in f.vertices):
                ring = [point(i) for i in f.vertices]
                # The paint from the side of the hand. Below the cuff the leather has no stitches.
                kit.face([v for v, _ in ring], [sheets.patch_uv("bananaSkin", clamp(.5 + (p.z - .02) * 4.5), clamp(.20 + (p.y - .59) * 3.6)) for _, p in ring], THINGS)
        start = len(kit.part.points)
        both = own | body.group(arm)
        kit.lathe([(.027, -.022), (.036, .004), (.055, .066), (.049, .069)], root, way, 14, ("canvas", 0, 1, .15, .9))
        around = [(high, p - way * high) for p in (unity(mesh.data.vertices[i].co) - root for i in both) for high in (p.dot(way),) if -.05 < high < .11]
        for k in range(start, len(kit.part.points)):
            # As wide as the glove and the sleeve are there.
            p = unity(kit.part.points[k]) - root
            high = p.dot(way)
            out = (p - way * high).normalized()
            near = [far.dot(out) for other, far in around if abs(other - high) < (.012 if high < -.01 else .024) and far.length > .001 and far.normalized().dot(out) > .6]
            wide = max(near or [.030]) + (.006 if high < -.01 else .009 if high < .03 else .013 if high < .068 else .008)
            kit.part.points[k] = Vector(to_blender(root + way * high + out * wide))
        # One end goes with the hand, and the other one with the sleeve.
        hand, both, sleeve = (body.places(one) for one in (own, both, body.group(arm)))
        for k in range(start, len(kit.part.points)):
            p = unity(kit.part.points[k])
            high = (p - root).dot(way)
            weights[k] = body.moved_like(p, hand if high < -.01 else both if high < .03 else sleeve)


def rig(obj, weights, skeleton):
    groups = {}
    for index, own in enumerate(weights):
        total = sum(own.values())
        for name, weight in own.items():
            if name not in groups:
                groups[name] = obj.vertex_groups.new(name=name)
            groups[name].add([index], weight / total, "REPLACE")
    obj.parent = skeleton
    obj.modifiers.new("Armature", "ARMATURE").object = skeleton


def make(name, body):
    kit, weights = Kit(), {}
    if name in HATS:
        wide, high, place = size_of(name, body)
        outfits.wear(kit, HATS[name], wide, high, place, None if name == "Beanie" else body.feather)
        for k in range(len(kit.part.points)):
            weights[k] = {"Head": 1.0}
    elif name == "Gardener":
        apron(kit, body)
        for k in range(len(kit.part.points)):
            weights[k] = hanging(body, unity(kit.part.points[k]))
        gloves(kit, body, weights)
    else:
        scarf(kit, body, weights)
    obj = kit.finish(name + "_" + body.name, looks.material, None, .15, .55, False)
    obj["made"] = "ArtSource/Outfits/build_outfits.py"
    if len(obj.data.vertices) != len(weights):
        raise SystemExit("Some points have no bone")
    return obj, [weights[k] for k in range(len(weights))]


def character(name):
    """Brings somebody into this file, with their levels of detail. All of them have the same skeleton."""
    with bpy.data.libraries.load(os.path.join(FOLDER, name + ".blend")) as (there, here):
        here.objects = list(there.objects)
    for one in here.objects:
        bpy.context.scene.collection.objects.link(one)
    bpy.context.view_layer.update()
    return Body(name), next(one for one in here.objects if one.type == "ARMATURE")


def picture(folder, name, obj, body):
    for one in bpy.data.objects:
        one.hide_render = one.type == "MESH" and one not in (obj, body.mesh) or one.type in ("LIGHT", "CAMERA")
    looks.light(bpy.context.scene, 2.6)
    looks.camera(bpy.context.scene, 420, 560)
    hat = name in HATS
    for number, turn in enumerate((20, 110, 205)):
        a = math.radians(turn)
        looks.shoot(os.path.join(folder, f"{name}-{body.name}-{number}.png"), (math.sin(a) * 4.2, -math.cos(a) * 4.2, 1.50 if hat else 1.2), (0, 0, 1.5 if hat else .98), 205 if hat else 125)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    folder = arguments[arguments.index("--render") + 1] if "--render" in arguments else None
    everything = (*HATS, "Gardener", "Scarf")
    for name in [one for one in everything if one in arguments] or everything:
        path = os.path.join(FOLDER, name + ".blend")
        if folder is None and os.path.exists(path) and "--force" not in arguments:
            print("KEPT", path)
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.unit_settings.system = "METRIC"
        kept, shared = [], None
        for one in CHARACTERS:
            body, skeleton = character(one)
            obj, weights = make(name, body)
            shared = shared or skeleton
            rig(obj, weights, shared)
            print("MADE", obj.name, looks.triangles(obj), "triangles", "bones", len(obj.vertex_groups))
            if folder:
                picture(folder, name, obj, body)
            kept.append(obj)
            # Only the first one is in view when somebody opens the file, because they all are in the same place.
            obj.hide_set(len(kept) > 1)
        if folder:
            continue
        for one in list(bpy.data.objects):
            if one not in (*kept, shared):
                bpy.data.objects.remove(one)
        shared.name = "HumanSkeleton"
        looks.save(path)


if __name__ == "__main__":      # ArtSource/Glasses uses the rest
    main()
