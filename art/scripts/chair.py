"""Draws the injection chair: a whole laboratory machine that happens to have a seat.

It is advanced from the start and gets more so: the frame has three grades, and the machines behind it are fitted one by one.
Three layers: `far` (machines that are only there to be looked at), `back` and `front`, with the player between the last two.
A fourth, `light`, holds lightning and sparks and is added on top of everything. The chair faces right.
One pixel here is two in the game. A `Pose` says how far each moving part has gone, so every movement is drawn anew.
usage: chair.py --preview PICTURE.png (the chair with more and more parts)
       chair.py MODS/INFUSER (all pictures for the game; medicine is drawn in KEY colours, which the game replaces)
"""
import math
import os
import sys
from concurrent.futures import ProcessPoolExecutor
from dataclasses import dataclass

import numpy as np
from PIL import Image

sys.path.insert(0, os.environ.get("ART", os.path.dirname(os.path.abspath(__file__))))
from shading import Canvas, limb, polygon, oval, ramp

WIDTH, HEIGHT = 88, 68
LEFT, TOP = 24, 13  # Room for the machines behind the chair and for the arm.
LOOP = 8  # Pictures after which everything that runs forever starts again.
FLOOR = 67  # The row where the ground begins.
OUTLINE = (15, 13, 24)
GUN = ramp("#121722", "#1f2939", "#314052", "#475a6c", "#66798a", "#9fb1b8")
PLATE = ramp("#232c44", "#46587a", "#7188a6", "#a0b6c8", "#cddde2", "#f4fbf8")
EXO = ramp("#0a0c1a", "#141830", "#222849", "#343d68", "#515e90", "#8b9dc8")
STEEL = ramp("#1a2232", "#33425a", "#51667d", "#758c9d", "#a0b4bb", "#d5e2e0")
VIOLET = ramp("#15152e", "#28294f", "#414678", "#626ba2", "#8d9bcd", "#cfdcf6")
INK = ramp("#07080f", "#10121f", "#1b1e31", "#2b2f49", "#454b6b", "#8289ab")
FAR = ramp("#0b0d18", "#141828", "#1e2438", "#2a324a", "#39435e", "#566484")
PADS = {1: ramp("#111c30", "#1b2c44", "#294059", "#3d5a72", "#587a8e", "#8fb0ba"), 2: ramp("#151030", "#271c4e", "#3f2f74", "#5d4a9c", "#8672c4", "#bdaee8"), 3: ramp("#1c0a24", "#38123e", "#5c1f58", "#8a3474", "#bb5c93", "#eaa6c4")}
BRASS = ramp("#4f2c16", "#8c5420", "#c98b30", "#f2c65a", "#fff3b4")
AMBER = ramp("#6b2f10", "#b8611a", "#f29a2b", "#ffd05c", "#fff6bf")
CRIMSON = ramp("#4a0d24", "#8f1734", "#d92f3f", "#ff7059", "#ffd0a6")
CYAN = ramp("#0d3a56", "#167391", "#2fc0d0", "#8df2ea", "#f0fffb")
DEAD = ramp("#1c2430", "#28343f", "#374750", "#4a5c62", "#6b7d80")
KEY = np.array([(255, 0, 40 * i) for i in range(5)], float)  # Infuser/Chair/Pictures.cs replaces these, and the same at 55%.
LIQUIDS = {"amber": AMBER, "crimson": CRIMSON, "cyan": CYAN, "key": KEY}
BODY = {1: GUN, 2: EXO, 3: INK}
TRIM = {1: STEEL, 2: VIOLET, 3: PLATE}

NECK = (31.5, 30.5)  # Where the needle goes in.


@dataclass
class Pose:
    open: float = 1.0  # 0: folded, nobody sits. 1: arms, footrest and screens are out.
    clamp: float = 0.0  # 1: the player is held.
    reach: float = 0.0  # 1: the needle is in.
    level: float = 1.0  # What is left in the syringe and the tank.
    flow: float = None  # Phase of the drops in the hose.
    tick: int = 0
    charge: float = 0.0  # Before the blow: small arcs, the lights race.
    blast: float = None  # Seconds since the blow.
    liquid: str = "amber"


def ease(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def part_of(t, begin, end):
    """Lets the parts of a movement follow one another."""
    return ease((t - begin) / (end - begin))


def mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


class Moved:
    """Draws everything a bit further right and down."""

    def __init__(self, draw):
        self.draw = draw

    def move(self, points):
        if not isinstance(points[0], tuple):  # An oval: left, top, right, bottom.
            points = [tuple(points[:2]), tuple(points[2:])]
        return [(x + LEFT * 4, y + TOP * 4) for x, y in points]

    def __getattr__(self, name):
        return lambda points, **options: getattr(self.draw, name)(self.move(points), **options)


class Lower(Canvas):
    def mask(self, draw_shape):
        return super().mask(lambda draw: draw_shape(Moved(draw)))

    def dot(self, x, y, color, within=None):
        super().dot(x + LEFT, y + TOP, color, within)


class Layers:
    def __init__(self):
        self.done = {name: Image.new("RGBA", (WIDTH, HEIGHT)) for name in ("far", "back", "front", "light")}
        self.glow = []  # x, y, radius, colour of the light around it.

    def add(self, where, draw, outline=OUTLINE):
        canvas = Lower(WIDTH, HEIGHT)
        draw(canvas)
        self.done[where].alpha_composite(canvas.picture(outline) if outline else Image.fromarray(canvas.pixels.astype(np.uint8)))


def box(x, y, w, h):
    return [(x, y), (x + w, y), (x + w, y + h), (x, y + h)]


def plate(c, points, metal, base=0.5):
    """A flat panel with a hard, chamfered edge."""
    return c.part(polygon(points), metal, roundness=0.9, contrast=0.7, base=base - 0.1)


def around(center, angle, points):
    """Turns points about a hinge."""
    s, k = math.sin(angle), math.cos(angle)
    return [(center[0] + x * k - y * s, center[1] + x * s + y * k) for x, y in points]


def lamp(grade, pose):
    """The colour of the small lights: calm, or a warning while someone is held."""
    if pose.charge > 0 or pose.blast is not None:
        return LIQUIDS[pose.liquid]
    if pose.clamp > 0.5:
        return CRIMSON
    return CYAN if pose.open > 0.2 else ramp("#0b2433", "#114457", "#1b6f80", "#2f9aa3", "#5fc4c4")


# ---- the frame ----------------------------------------------------------------------------------------------------

def frame(layers, grade, pose):
    metal, trim, pad, light = BODY[grade], TRIM[grade], PADS[grade], lamp(grade, pose)

    def base(c):
        plate(c, [(12, 54), (15, 50.6), (40, 50.6), (44, 54)], metal, 0.46)
        plate(c, [(20, 50.8), (23, 47.6), (34.6, 47.6), (37.5, 50.8)], trim, 0.42)
        c.line([(17, 52.6), (39.5, 52.6)], light[1], 1)
        for i in range(6):
            c.dot(18 + i * 4, 52, light[4 if (i + pose.tick) % 4 == 0 else 2])
    layers.add("back", base)

    def column(c):
        plate(c, [(23.6, 42), (34, 42), (31.6, 45), (26, 45)], metal, 0.5)
    layers.add("back", column)

    def beam(c):
        for y, half in ((45.6, 1.4), (46.6, 2.4), (47.4, 3.2))[:1 + grade]:
            c.line([(28.8 - half, y), (28.8 + half, y)], light[3], 1)
    layers.add("back", beam, None)
    layers.glow.append((28.8, 47, 8 + grade * 2, light[2]))

    # The leg rest hangs down until someone sits.
    knee, turn = (36, 41.5), math.radians(82 - 52 * part_of(pose.open, 0, 0.45))

    def leg_rest(c):
        plate(c, around(knee, turn, [(-1, -1.5), (8.5, -1.3), (8.5, 1.3), (-1, 1.7)]), metal, 0.5)
        plate(c, around(knee, turn, [(7.4, -3.6), (9.4, -3.6), (9.4, 1.4), (7.4, 1.4)]), trim, 0.55)
        x, y = around(knee, turn, [(4, 0.3)])[0]
        c.dot(x - 0.5, y - 0.5, light[3])
    layers.add("back", leg_rest)

    def back(c):
        plate(c, [(16.8, 17), (19.5, 13.4), (25.4, 12.6), (27.4, 15), (28.8, 39), (19.6, 41)], metal, 0.46)
        plate(c, [(17.6, 18), (19.6, 15), (21, 15), (22.6, 38), (20.4, 39)], trim, 0.52)  # The edge that catches the light.
        inside = c.part(polygon([(21.4, 23.4), (26, 22.8), (27.4, 38), (22.6, 39)]), pad, roundness=1.3, base=0.5)
        for y in (28, 33):
            shift = (y - 22) * 0.088
            c.line([(21 + shift, y + 0.5), (27.4 + shift, y - 0.2)], pad[1], 1, inside)
        for y in (20, 25, 30, 35):
            c.dot(18.6 + (y - 18) * 0.09, y, light[3 if (y // 5 + pose.tick) % 4 else 4])
    layers.add("back", back)

    def crest(c):
        plate(c, [(25, 13.6), (19, 9), (13.6, 9.6), (15.4, 13.4), (17.4, 19)], trim, 0.5)
        c.line([(16.4, 11.2), (19.6, 11.6)], light[3], 1)
        if grade > 1:  # Ribs along the spine.
            for i in range(4):
                x, y = 17 + i * 0.5, 20 + i * 4.6
                plate(c, [(x + 2, y), (x - 2.6 - grade * 0.4, y - 1.6), (x - 2, y + 1.6), (x + 2, y + 2.6)], metal, 0.6)
        c.line([(18.6, 17), (21, 37)], light[2], 1)
        c.line([(19.4, 23), (20.4, 32)], light[3], 1)
    layers.add("back", crest)

    def head(c):
        plate(c, [(21, 15.4), (26.4, 14.6), (28, 16.4), (28.2, 21), (26.4, 23), (21.8, 23.4)], trim, 0.44)
        c.part(polygon([(22.6, 17), (26.4, 16.6), (26.8, 21.4), (23, 21.8)]), pad, roundness=1.1, base=0.56)
    layers.add("back", head)

    def seat(c):
        plate(c, [(20.6, 40.2), (36.6, 39.4), (38.6, 41), (35, 44), (23, 44)], metal, 0.42)
        c.part(polygon([(22.4, 38.2), (35.4, 37.6), (37, 39), (36, 40.6), (23, 41.2)]), pad, roundness=1.1, base=0.6)
        c.line([(25, 42.6), (34, 42.2)], light[2], 1)
    layers.add("back", seat)

    # The armrest swings down beside the player.
    hinge, down = (24, 38), part_of(pose.open, 0.15, 0.6)
    swing = math.radians(-78 * (1 - down) - 3)

    def armrest(c):
        plate(c, around(hinge, swing, [(-1, -1.4), (8.6, -1.4), (9.6, -0.4), (8.4, 1.4), (-1, 1.6)]), trim, 0.52)
        a, b = around(hinge, swing, [(2, 0.4), (7.4, 0.4)])
        c.line([a, b], light[2], 1)
        c.part(oval(*hinge, 2, 2), metal, roundness=0.8, base=0.5)
        c.dot(hinge[0] - 0.5, hinge[1] - 0.5, trim[5])
    layers.add("front", armrest)

    if pose.clamp > 0.02:
        hold(layers, grade, pose, light)


def hold(layers, grade, pose, light):
    """A bar over the chest, a cuff on the wrist and one on the ankle. They close from the chair, one after another."""
    trim, metal = TRIM[grade], BODY[grade]
    chest, wrist, ankle = part_of(pose.clamp, 0, 0.6), part_of(pose.clamp, 0.25, 0.8), part_of(pose.clamp, 0.45, 1)

    def draw(c):
        length = 11 * chest
        if length > 1:
            plate(c, [(22.6, 32), (22.6 + length, 32.6), (22.6 + length, 34.8), (22.6, 34.6)], metal, 0.56)
            if chest > 0.9:
                plate(c, [(32, 31.4), (34.4, 31.8), (34.2, 36), (32, 35.6)], trim, 0.56)
                c.dot(32.6, 33.2, light[4])
        rise = 3.4 * wrist
        if rise > 1:
            plate(c, [(28.2, 37 - rise), (31.2, 37 - rise), (31.4, 38.4), (28, 38.4)], trim, 0.56)
            c.dot(29.2, 36.6 - rise / 2, light[3])
        rise = 4.4 * ankle
        if rise > 1:
            plate(c, [(35.6, 43.6 - rise), (38.2, 44.4 - rise), (37.4, 45), (35, 44)], trim, 0.56)
            c.dot(36.2, 42, light[3])
    layers.add("front", draw)
    layers.glow.append((31, 34, 9 * pose.clamp, light[2]))


# ---- the parts ----------------------------------------------------------------------------------------------------

def curve(a, b, c, steps=16):
    return [((1 - t) ** 2 * a[0] + 2 * t * (1 - t) * b[0] + t * t * c[0], (1 - t) ** 2 * a[1] + 2 * t * (1 - t) * b[1] + t * t * c[1]) for t in (i / steps for i in range(steps + 1))]


def hose(c, points, colour, flow, liquid):
    c.line(points, colour, 1.2)
    if flow is not None:
        for i, (x, y) in enumerate(points):
            if (i - flow * 4) % 4 < 1.6:
                c.dot(x - 0.5, y - 0.5, liquid[3])


def tank(c, x, y, h, liquid, level, metal, trim):
    glass = c.part(polygon(box(x, y, 5.4, h)), (CYAN[:4] * 0.3 + GUN[:4] * 0.45), roundness=0.8, base=0.4)
    top = y + h * (1 - level)
    if level > 0.05:
        inside = c.part(polygon(box(x + 0.6, top, 4.2, y + h - top)), liquid, roundness=1, base=0.5, edge=False)
        c.line([(x, top + 0.4), (x + 5, top + 0.4)], liquid[4], 1, inside)
    c.line([(x + 1.2, y + 1), (x + 1.2, y + h - 1)], (228, 248, 250), 1, glass)
    c.line([(x, y + h / 2), (x + 5, y + h / 2)], metal[2], 1)  # A band around the glass.
    plate(c, [(x - 0.4, y + 0.4), (x + 0.6, y - 2.4), (x + 4.8, y - 2.4), (x + 5.8, y + 0.4)], trim, 0.5)
    plate(c, [(x - 0.4, y + h - 0.4), (x + 5.8, y + h - 0.4), (x + 5, y + h + 2), (x + 0.4, y + h + 2)], metal, 0.5)


def tanks(layers, grade, pose, liquid, both):
    """They stand behind the back. Folded, they sink into their rack."""
    metal, trim = BODY[grade], TRIM[grade]
    down = 5 * (1 - part_of(pose.open, 0.2, 0.7))
    names = ("amber", "crimson" if liquid == "amber" else liquid) if both else (liquid,)
    places = ((3.6, 21), (10.4, 24)) if both else ((9.8, 21),)

    def draw(c):
        for name, (x, y) in zip(names, places):
            tank(c, x, y + down, 37 - y - down, LIQUIDS[name], 0.9 * pose.level if name == liquid else 0.86, metal, trim)
        left = places[0][0] - 1.6
        plate(c, [(left, 36.6), (18.6, 36.6), (20, 42), (left + 2, 42)], metal, 0.46)
        c.line([(left + 2.4, 39.4), (17, 39.4)], trim[3], 1)
        c.part(limb([(left + 4, 42), (left + 6, 48), (18, 51.4)], [2, 2, 2]), metal, roundness=0.7, base=0.45)
    x, y = places[names.index(liquid)]
    layers.add("back", lambda c: hose(c, curve((x + 2.7, y - 2 + down), (x + 3.4, y - 6), (18, 23), 12), LIQUIDS[liquid][1], pose.flow, LIQUIDS[liquid]))
    layers.add("back", draw)
    for name, (x, y) in zip(names, places):
        layers.glow.append((x + 2.7, 30, 9, LIQUIDS[name][2]))


def syringe(c, tip, angle, liquid, level, metal, light=None):
    along = lambda d, side=0: (tip[0] - math.cos(angle) * d - math.sin(angle) * side, tip[1] - math.sin(angle) * d + math.cos(angle) * side)
    c.line([along(0), along(4)], PLATE[5], 1)
    c.part(polygon([along(3.6, -1.9), along(9.2, -1.9), along(9.2, 1.9), along(3.6, 1.9)]), DEAD, roundness=0.8, base=0.45)
    if level > 0.08:
        end = 3.6 + 5.6 * level
        c.part(polygon([along(3.6, -1.9), along(end, -1.9), along(end, 1.9), along(3.6, 1.9)]), liquid, roundness=0.9, base=0.52)
    c.part(polygon([along(8.8, -2.6), along(10.6, -2.2), along(10.6, 2.2), along(8.8, 2.6)]), metal, roundness=0.7, base=0.56)
    if light is not None:
        c.dot(*(v - 0.5 for v in along(9.7)), light[4])
    return along(10.4)


def angles_to(root, wrist, link):
    """The two joints that bring the wrist there, with the elbow above."""
    dx, dy = wrist[0] - root[0], wrist[1] - root[1]
    bend = math.acos(min(1, math.hypot(dx, dy) / (2 * link)))
    turn = math.atan2(dy, dx)
    return turn - bend, turn + bend


def arm(layers, grade, pose, liquid):
    """Folded behind the back, it swings over the head. Then the needle comes down in front."""
    metal, trim, light, link = BODY[grade], TRIM[grade], lamp(grade, pose), 13.5
    root, full = (20.5, 15), math.tau
    ready_angle, goal_angle = math.radians(104), math.radians(146)

    def solve(tip, needle):
        wrist = tip[0] - math.cos(needle) * 10.4, tip[1] - math.sin(needle) * 10.4
        return angles_to(root, wrist, link)
    ready, goal = solve((43, 21.5), ready_angle), solve((NECK[0] + 0.5, NECK[1]), goal_angle)
    stowed = math.radians(112) - full, math.radians(-80) - full, math.radians(92) - full  # The needle always points down.
    out, near = part_of(pose.open, 0.3, 1), ease(pose.reach)
    first = mix((stowed[0],), (ready[0],), out)[0]
    second = mix((stowed[1] + full,), (ready[1],), out)[0]
    needle = mix((stowed[2] + full,), (ready_angle,), out)[0]
    if near > 0:
        tip = mix((43, 21.5), (NECK[0] + 0.5, NECK[1]), near)
        tip = tip[0] + math.sin(near * math.pi) * 3, tip[1]
        needle = mix((ready_angle,), (goal_angle,), near)[0]
        first, second = solve(tip, needle)
    elbow = root[0] + math.cos(first) * link, root[1] + math.sin(first) * link
    wrist = elbow[0] + math.cos(second) * link, elbow[1] + math.sin(second) * link
    tip = wrist[0] + math.cos(needle) * 10.4, wrist[1] + math.sin(needle) * 10.4

    def beam(c, a, b, wide, narrow, colours):
        angle = math.atan2(b[1] - a[1], b[0] - a[0])
        far = math.hypot(b[0] - a[0], b[1] - a[1])
        plate(c, around(a, angle, [(0, -wide), (far * 0.7, -wide), (far, -narrow), (far, narrow), (0, wide)]), colours, 0.52)
        c.line(around(a, angle, [(3, 0.3), (far - 3, 0.3)]), light[2] if grade > 1 else colours[1], 1)

    def draw(c):
        beam(c, root, elbow, 2.1, 1.5, metal)
        beam(c, elbow, wrist, 1.8, 1.2, trim)
        syringe(c, tip, needle, liquid, pose.level, trim, light)
        for (x, y), r in ((root, 2.9), (elbow, 2.3), (wrist, 1.9)):
            c.part(oval(x, y, r, r), metal if r != 2.3 else BRASS if grade == 3 else metal, roundness=0.8, base=0.5)
            c.dot(x - 0.5, y - 0.5, light[4] if r != 2.3 else trim[5])
    where = "front" if out > 0.55 else "back"
    layers.add(where, draw)
    if pose.flow is not None:
        lift = lambda a, b, n: [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n - 2.6) for i in range(n + 1)]
        layers.add("front", lambda c: hose(c, lift(root, elbow, 9) + lift(elbow, wrist, 9)[1:], liquid[1], pose.flow, liquid), None)
    layers.glow.append((*mix(tip, wrist, 0.6), 7, liquid[2]))


def ring(layers, pose):
    """A scanner that comes out of the headrest and hovers around the head."""
    out = part_of(pose.open, 0.5, 1)
    if out < 0.05:
        return
    light = lamp(3, pose)
    center, rx, ry = (28.8, 17.5), 7.6 * out, 2.1 * out
    half = lambda begin, end: [(center[0] + math.cos(a) * rx, center[1] + math.sin(a) * ry) for a in np.linspace(begin, end, 20)]
    layers.add("back", lambda c: c.line(half(math.pi, math.tau), EXO[4], 1))

    def near(c):
        c.line(half(0, math.pi), PLATE[4], 1)
        for i in range(5):
            a = math.pi * (i + 0.5) / 5
            c.dot(center[0] + math.cos(a) * rx - 0.5, center[1] + math.sin(a) * ry, light[4 if (i + pose.tick) % 4 == 0 else 2])
    layers.add("front", near)
    layers.glow.append((*center, 10 * out, light[2]))


def screens(layers, pose, liquid):
    """Pictures of light above a small projector. They open like a slit."""
    out = part_of(pose.open, 0.6, 1)
    light = lamp(3, pose)

    def projector(c):
        plate(c, [(49, 54), (50.5, 51.4), (58.5, 51.4), (60, 54)], EXO, 0.5)
        c.line([(52, 52.4), (57, 52.4)], light[3], 1)
    layers.add("front", projector)
    if out < 0.05:
        return

    def draw(c):
        for y in range(44, 51, 2):  # The beam, with gaps.
            half = 1.5 + (50 - y) * 0.6
            c.line([(54.5 - half, y), (54.5 + half, y)], CYAN[1], 1)
        for x, y, w, h, kind in ((48, 21, 13, 10, "pulse"), (48, 34, 13, 8, "bars")):
            middle, tall = y + h / 2, h * out
            y0, y1 = middle - tall / 2, middle + tall / 2
            c.part(polygon([(x, y0), (x + w, y0), (x + w, y1), (x, y1)]), np.array([CYAN[0] * k for k in (0.5, 0.7, 0.85, 1.0)]), roundness=1, base=0.45, edge=False)
            for a, b in (((x, y0), (x + 4, y0)), ((x, y0), (x, y0 + tall * 0.4)), ((x + w - 4, y1), (x + w, y1)), ((x + w, y1 - tall * 0.4), (x + w, y1))):
                c.line([a, b], light[3], 1)  # Only the corners have an edge.
            if out < 0.95:
                continue
            if kind == "pulse":
                c.line([(x + 1.5 + i, y + 5.4 + {3: -3, 4: 2.4, 5: -1}.get((i + pose.tick) % 8, 0)) for i in range(int(w) - 2)], liquid[3], 1)
            else:
                for i, colours in enumerate((AMBER, CRIMSON, CYAN)):
                    long = 4 + (pose.tick * (i + 1) + i * 3) % 8 * 0.8
                    c.line([(x + 2, y + 2 + i * 2), (x + 2 + long, y + 2 + i * 2)], colours[3], 1)
    layers.add("front", draw, None)
    layers.glow.append((54.5, 31, 12 * out, light[1]))


# ---- the machines behind it ---------------------------------------------------------------------------------------

def servers(layers, pose, light):
    """A cabinet full of blinking lights."""
    def draw(c):
        plate(c, [(-21, 54), (-21, 25), (-19, 22.6), (-10, 22.6), (-8, 25), (-8, 54)], FAR, 0.6)
        for i in range(6):
            y = 26 + i * 4.4
            c.part(polygon(box(-19, y, 9, 3.2)), INK, roundness=0.6, base=0.35)
            for j in range(4):
                on = (i * 7 + j * 5 + pose.tick * (1 + i % 2)) % 8
                c.dot(-18 + j * 2, y + 1, light[3] if on < 3 else AMBER[2] if on == 4 else FAR[4])
        c.line([(-19, 53), (-10, 53)], light[2], 1)
    layers.add("far", draw)
    layers.glow.append((-14.5, 38, 8, light[1]))


def core(layers, pose, light):
    """A column of bound plasma."""
    def draw(c):
        c.part(polygon(box(-5.4, 14, 6.4, 34)), light[:4] * 0.55, roundness=1.2, base=0.45)
        for i in range(17):
            y = 15 + i * 2
            wave = math.sin(i * 0.9 + pose.tick * math.tau / LOOP) * 1.7
            c.dot(-2.6 + wave, y, light[4])
            c.dot(-2.6 - wave, y, light[3])
            c.dot(-2.6 + wave * 0.5, y + 1, light[3])
        for y in (24, 36):
            plate(c, box(-6.4, y, 8.4, 2), FAR, 0.7)
        plate(c, [(-7.4, 15), (-6, 9.6), (1.6, 9.6), (3, 15)], FAR, 0.7)
        plate(c, [(-7.4, 47), (3, 47), (5, 54), (-9, 54)], FAR, 0.7)
        c.line([(-5, 12.4), (0.6, 12.4)], light[3], 1)
    layers.add("far", draw)
    layers.glow.append((-2.2, 30, 13, light[2]))


def coil(layers, pose, light):
    """A discharge tower on top of the cabinet."""
    def draw(c):
        plate(c, [(-18, 23), (-16.4, 8), (-12.6, 8), (-11, 23)], FAR, 0.6)
        for i in range(5):
            half = 2.6 + i * 0.45
            plate(c, box(-14.5 - half, 9.4 + i * 2.8, half * 2, 1.4), BRASS if i % 2 else STEEL, 0.5)
        c.part(oval(-14.5, 5, 3.6, 3), VIOLET, roundness=1, base=0.5)
        c.dot(-15.6, 3.6, light[4])
    layers.add("far", draw)
    if pose.tick % 4 < 2 and pose.open > 0.3:
        bolt(layers, (-11.5, 5), (-3, 9.6), light, pose.tick, 1.6, where="far")
    layers.glow.append((-14.5, 5, 9, light[2]))


def pipes(layers, light, pose):
    """Thick lines from the machines to the chair."""
    def draw(c):
        for y, colours in ((44, STEEL), (47.4, FAR)):
            points = curve((-9, y), (4, y + 7), (17, 49.6), 18)
            c.line(points, colours[1], 2.4)
            c.line([(x, v - 0.6) for x, v in points], colours[4], 1)
            for i in range(0, 18, 3):
                x, v = points[i]
                c.dot(x, v, light[4 if (i // 3 - pose.tick) % 4 == 0 else 1])
    layers.add("far", draw)


def reactor(layers, pose, light):
    """A great wheel behind the chair. It turns."""
    x0, y0, r = 21, 20, 20
    turn = pose.tick * math.tau / 5 / LOOP  # After one loop every second tooth has taken the place of another.

    def draw(c):
        plate(c, [(15, 54), (18, 36), (25, 36), (28, 54)], FAR, 0.6)
        ring_points = lambda radius: [(x0 + math.cos(a) * radius, y0 + math.sin(a) * radius) for a in np.linspace(0, math.tau, 72)]
        c.line(ring_points(r - 1.8), FAR[0], 5.4)
        c.line(ring_points(r - 1.8), FAR[3], 3.6)
        c.line(ring_points(r - 0.4), FAR[5], 1)
        c.line(ring_points(r - 4.6), light[2], 1)
        for i in range(10):
            a = turn + math.tau * i / 10
            along = lambda radius, side: (x0 + math.cos(a + side) * radius, y0 + math.sin(a + side) * radius)
            plate(c, [along(r + 1, -0.12), along(r + 1, 0.12), along(r - 4, 0.1), along(r - 4, -0.1)], VIOLET if i % 2 else BRASS, 0.5)
            c.dot(*along(r - 1.6, 0), light[4])
    layers.add("far", draw)
    layers.glow.append((x0, y0, 24, light[1]))


# ---- the blow -----------------------------------------------------------------------------------------------------

def bolt(layers, a, b, colours, seed, wild=3.0, thick=False, where="light"):
    """A jagged line of light with a coloured edge, and a branch."""
    rng = np.random.default_rng(seed)
    points = [np.array(a, float), np.array(b, float)]
    while len(points) < 9:
        wild *= 0.62
        longer = [points[0]]
        for p, q in zip(points, points[1:]):
            d = q - p
            across = np.array([-d[1], d[0]]) / (np.hypot(*d) + 0.01)
            longer += [(p + q) / 2 + across * rng.uniform(-1, 1) * wild * 1.7, q]
        points = longer
    branch = [points[4], points[4] + rng.uniform(-4, 4, 2), points[4] + rng.uniform(-7, 7, 2)]

    def draw(c):
        c.line([tuple(p) for p in branch], colours[2], 1)
        if thick:
            c.line([tuple(p) for p in points], colours[3], 2.6)
        c.line([tuple(p) for p in points], colours[4] if thick else colours[3], 1)
    layers.add(where, draw, None)


BODY_AT = (30, 32)


def blow(layers, grade, pose, liquid):
    """Arcs while it charges; then lightning into the body, a ring of pressure, sparks and steam. A higher grade is wilder."""
    rng = np.random.default_rng(pose.tick * 7 + 1)
    homes = [(20, 14), (22, 38), (36, 41), (18, 26), (36, 30)]
    if pose.charge > 0:
        for i in range(1 + round(pose.charge * (1 + grade))):
            a = homes[rng.integers(len(homes))]
            bolt(layers, a, (a[0] + rng.uniform(3, 10), a[1] + rng.uniform(-5, 5)), liquid, pose.tick * 11 + i, 2)
        layers.glow.append((*BODY_AT, 14 * pose.charge, liquid[3]))
    if pose.blast is None:
        return
    t = pose.blast
    if t < 0.24:
        sources = [(36, 9), (17, 12), (-14, 5), (26, 47), (3, 9)][:1 + grade + (grade == 3)]
        for i, a in enumerate(sources):
            end = [(33, 20), (24, 28), (23, 31), (30, 41), (24, 23)][i]  # The edge of the body: the body itself stays clear.
            bolt(layers, a, end, liquid, pose.tick * 13 + i, 4, t < 0.13)
    elif t < 0.95:
        for i in range(max(1, round((1 + grade) * (1 - t)))):
            a = BODY_AT[0] + rng.uniform(-7, 7), BODY_AT[1] + rng.uniform(-13, 10)
            bolt(layers, a, (a[0] + rng.uniform(-7, 7), a[1] + rng.uniform(-6, 6)), liquid, pose.tick * 17 + i, 2)
    if t < 0.36:
        size = 13 + ease(t * 3) * (13 + 5 * grade)

        def wave(c):
            points = [(BODY_AT[0] + math.cos(a) * size, BODY_AT[1] + math.sin(a) * size * 0.8) for a in np.linspace(0, math.tau, 60)]
            for i in range(0, 59):
                if t < 0.15 or i % 4 < 3 - t * 5:
                    c.line(points[i:i + 2], liquid[4 if t < 0.15 else 3], 1.8 if t < 0.2 else 1)
        layers.add("light", wave, None)
    fixed = np.random.default_rng(5)

    def sparks(c):
        for i in range(10 + 8 * grade):
            angle, speed, life = fixed.uniform(-math.pi, 0.5), fixed.uniform(35, 85), fixed.uniform(0.3, 0.8)
            if t < life:
                at = lambda u: (BODY_AT[0] + math.cos(angle) * speed * u, BODY_AT[1] + math.sin(angle) * speed * u + 60 * u * u)
                c.line([at(0.13 + t), at(0.15 + t)], liquid[4 if t < life / 2 else 3], 1)
    layers.add("light", sparks, None)
    if 0.12 < t < 1:
        def steam(c):
            for i, (x, way) in enumerate(((17, -1), (38, 1), (14, -1), (42, 1))):
                u = t - 0.12 - i * 0.04
                if u > 0:
                    size = (1.2 + u * 4) * (1 - u * 0.8)
                    c.part(oval(x + way * u * 16, 49 - u * 14 - i, size * 1.4, size), STEEL[2:] * 0.9, roundness=1, edge=False)
        layers.add("front", steam, None)
    layers.glow.append((*BODY_AT, 30 * max(0, 1 - t), liquid[3]))


def chair(parts, liquid="amber", pose=None):
    """`parts`: the grade of the frame, and which parts are fitted."""
    pose, layers, grade = pose or Pose(), Layers(), parts["frame"]
    pose.liquid = liquid
    colours, light = LIQUIDS[liquid], lamp(1, pose)
    if "reactor" in parts:
        reactor(layers, pose, light)
    if "coil" in parts:
        coil(layers, pose, light)
    if "core" in parts:
        core(layers, pose, light)
    servers(layers, pose, light)
    pipes(layers, light, pose)
    if pose.open < 0.6:
        arm(layers, grade, pose, colours)
    tanks(layers, grade, pose, liquid, "tanks" in parts)
    frame(layers, grade, pose)
    if "ring" in parts:
        ring(layers, pose)
    if pose.open >= 0.6:
        arm(layers, grade, pose, colours)
    if "screens" in parts:
        screens(layers, pose, colours)
    blow(layers, grade, pose, colours)
    return layers


STAGES = [dict(frame=1, core=1), dict(frame=2, core=1, tanks=1, coil=1, screens=1), dict(frame=3, core=1, tanks=1, coil=1, screens=1, ring=1, reactor=1)]
GROWTH = [STAGES[0], dict(frame=1, core=1, tanks=1), dict(frame=1, core=1, tanks=1, coil=1), STAGES[1], dict(frame=2, core=1, tanks=1, coil=1, screens=1, ring=1), STAGES[2]]


def growth():
    sheet = Image.new("RGBA", (WIDTH * 3, HEIGHT * 2), (52, 46, 66, 255))
    for i, parts in enumerate(GROWTH):
        layers = chair(parts)
        for name in ("far", "back", "front"):
            sheet.alpha_composite(layers.done[name], (i % 3 * WIDTH, i // 3 * HEIGHT))
    return sheet.resize((sheet.width * 5, sheet.height * 5), Image.NEAREST).convert("RGB")


# ---- for the game -------------------------------------------------------------------------------------------------

COLUMNS = 8
GRADES = {1: STAGES[0], 2: STAGES[1], 3: STAGES[2]}


def poses():
    """All pictures of the chair, in the order of Infuser/Core/Injection.cs."""
    main = [Pose(open=i / 9, tick=i) for i in range(10)]  # Opening.
    main += [Pose(tick=i) for i in range(LOOP)]  # Waiting for a choice.
    main += [Pose(clamp=i / 5, tick=i) for i in range(1, 6)]
    main += [Pose(clamp=1, reach=i / 5, tick=i) for i in range(1, 6)]
    main += [Pose(clamp=1, reach=1, level=1 - i / 9, flow=i / 2, charge=i / 9, tick=20 + i) for i in range(1, 10)]
    main += [Pose(clamp=1, reach=1, level=0, blast=i * 0.06 + 0.01, tick=30 + i) for i in range(17)]
    main += [Pose(clamp=1 - i / 5, reach=1 - i / 5, level=i / 5, tick=i) for i in range(1, 6)]
    main += [Pose(open=0, tick=i) for i in range(LOOP)]  # Empty.
    far = [Pose(open=0, tick=i) for i in range(LOOP)] + [Pose(tick=i) for i in range(LOOP)] + [Pose(charge=1, tick=i) for i in range(LOOP)]
    return main, far


def sheet(pictures):
    rows = -(-len(pictures) // COLUMNS)
    result = Image.new("RGBA", (WIDTH * COLUMNS, HEIGHT * rows))
    for i, picture in enumerate(pictures):
        result.paste(picture, (i % COLUMNS * WIDTH, i // COLUMNS * HEIGHT))
    return result


def draw(job):
    grade, liquid, pose = job
    return chair(GRADES[grade], liquid, pose).done


def sheets(grade, liquid="key"):
    main, far = poses()
    with ProcessPoolExecutor(6) as pool:
        drawn = list(pool.map(draw, [(grade, liquid, pose) for pose in main + far], chunksize=4))
    drawn, behind = drawn[:len(main)], drawn[len(main):]
    light = [d for d, pose in zip(drawn, main) if pose.charge > 0 or pose.blast is not None]
    return {"Back": sheet([d["back"] for d in drawn]), "Front": sheet([d["front"] for d in drawn]), "Light": sheet([d["light"] for d in light]),
            "Far": sheet([d["far"] for d in behind])}


def double(picture):
    return picture.resize((picture.width * 2, picture.height * 2), Image.NEAREST)


def tile():
    """The picture while placing: the part of the empty chair that stands on its own tiles. Per grade: facing left, facing right."""
    result = Image.new("RGBA", (4 * 18 * 2 * len(GRADES), 5 * 18))
    for grade, parts in GRADES.items():
        done = chair(parts, "amber", Pose(open=0)).done
        whole = done["back"].copy()
        whole.alpha_composite(done["front"])
        part = double(whole.crop((LEFT + 12, TOP + 14, LEFT + 44, TOP + 54)))
        for side, picture in enumerate((part.transpose(Image.FLIP_LEFT_RIGHT), part)):
            for x in range(4):
                for y in range(5):
                    result.paste(picture.crop((x * 16, y * 16, x * 16 + 16, y * 16 + 16)), (((grade - 1) * 2 + side) * 72 + x * 18, y * 18))
    return result


def icon():
    canvas = Canvas(18, 20)
    plate(canvas, [(3, 18), (5, 15.6), (13, 15.6), (15, 18)], STEEL, 0.5)
    canvas.line([(7, 14.5), (11, 14.5)], CYAN[3], 1)
    plate(canvas, [(3, 11), (14.6, 11), (13.4, 13.6), (5, 13.6)], GUN, 0.55)
    plate(canvas, [(3, 4), (5, 2), (8, 2), (9, 11), (4.4, 12)], STEEL, 0.52)
    canvas.part(polygon([(6, 4.4), (8.4, 4.2), (9, 10.6), (6.8, 10.8)]), PADS[1], roundness=1)
    canvas.line([(4.4, 5), (5.2, 10)], CYAN[3], 1)
    plate(canvas, [(6, 1.6), (13, 1), (13, 3), (6, 3.6)], STEEL, 0.5)
    canvas.part(polygon([(12, 3), (14.4, 3), (14.4, 7), (12, 7)]), AMBER, roundness=0.8)
    canvas.line([(13.2, 7), (13.2, 8.8)], PLATE[5], 1)
    return double(canvas.picture(OUTLINE))


def parts():
    """What is found in the world: the frame of grade 2 and the reactor of grade 3."""
    frame, reactor = Canvas(18, 18), Canvas(18, 18)
    plate(frame, [(3, 3), (7, 2), (8, 6), (6, 15), (2.6, 15)], EXO, 0.56)
    plate(frame, [(6, 12), (15, 11), (15.4, 14), (6, 15.6)], VIOLET, 0.52)
    frame.line([(5.4, 4.6), (4.6, 13)], CYAN[3], 1)
    frame.part(oval(12.5, 6, 2.6, 2.6), VIOLET, base=0.5)
    frame.dot(12, 6, CYAN[4])
    reactor.part(oval(9, 9, 7.2, 7.2), INK, base=0.5)
    reactor.part(oval(9, 9, 5, 5), PADS[3], base=0.6)
    reactor.part(oval(9, 9, 2.4, 2.4), CYAN, base=0.8)
    for angle in (45, 135, 225, 315):
        x, y = 9 + 6.6 * math.cos(math.radians(angle)), 9 + 6.6 * math.sin(math.radians(angle))
        plate(reactor, box(x - 1.2, y - 1.2, 2.6, 2.6), PLATE, 0.55)
    return double(frame.picture(OUTLINE)), double(reactor.picture(OUTLINE))


# 11 x 11 signs of the talents. o is the dark side, x the middle, w the light.
SIGNS = {
    "ThickBlood": "...........|..xx...xx..|.xwwx.xxxx.|.xwxxxxxxx.|.xxxxxxxxx.|.oxxxxxxxo.|..oxxxxxo..|...oxxxo...|....oxo....|.....o.....|...........",
    "QuickNerves": "......xx...|.....wx....|....wxx....|...wxx.....|..wxxxxx...|...ooxxo...|.....xo....|....xo.....|...xo......|...o.......|...........",
    "SteadyHands": ".....x.....|...xxxxx...|..x..x..x..|.x...w...x.|.x.......x.|xxxw.w.wxxx|.x.......x.|.o...w...o.|..o..x..o..|...ooxoo...|.....o.....",
    "HardSkin": "...........|.xxxxxxxxx.|.xwwxxxxxo.|.xwxxxxxxo.|.xwxxxxxxo.|.xxxxxxxxo.|..xxxxxxo..|..oxxxxxo..|...oxxxo...|....ooo....|...........",
    "SlowBurn": ".xxxxxxxxx.|..x.....x..|..xwwwwwx..|...xwwwx...|....xwx....|.....x.....|....x.x....|...x.w.x...|..x.www.x..|..xwwwwwx..|.ooooooooo.",
    "SecondWind": "...........|....xxx....|....xwx....|....xwx....|.xxxxwxxxx.|.xwwwwwwwx.|.oxxxwxxxo.|....xwx....|....xwx....|....ooo....|...........",
    "Overdose": "....xxx....|....xwx....|...xxwxx...|...xw..x...|..xwx...x..|..xw....x..|.xwwwwwwxx.|.xwwxwwxwx.|.xxwwxwwxo.|..oxxxxxo..|...ooooo...",
    "LastStand": "...xxxxx...|..xwwwxxx..|.xwwxxxxxx.|.xwxxxxxxx.|.xoooxoooo..|.xo.oxo.oo.|.xxxxoxxxo.|..oxxxxxo..|...x.x.x...|...o.o.o...|...........",
}
SIGN_COLOURS = {"ThickBlood": CRIMSON, "QuickNerves": AMBER, "SteadyHands": CYAN, "HardSkin": PLATE, "SlowBurn": AMBER, "SecondWind": CRIMSON, "Overdose": PADS[3], "LastStand": VIOLET}


def sign(name):
    picture = Image.new("RGBA", (16, 16))
    colours = {"o": SIGN_COLOURS[name][1], "x": SIGN_COLOURS[name][2], "w": SIGN_COLOURS[name][4]}
    for y, row in enumerate(SIGNS[name].split("|")):
        for x, mark in enumerate(row):
            if mark in colours:
                picture.putpixel((x + 2, y + 2), (*(int(v) for v in colours[mark]), 255))
    solid = np.array(picture)[..., 3] > 0
    edge = np.zeros_like(solid)
    for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        edge |= np.roll(solid, (dy, dx), (0, 1))
    for y, x in np.argwhere(edge & ~solid):
        picture.putpixel((int(x), int(y)), (*OUTLINE, 255))
    return double(picture)


def bar():
    """A syringe for the filling of a meter. The game draws the medicine into the hole at (13, 5), 40 x 6."""
    canvas = Canvas(68, 16)
    plate(canvas, [(1.6, 3.6), (4, 3.6), (4, 12.4), (1.6, 12.4)], STEEL, 0.56)
    plate(canvas, [(4, 6.6), (11, 6.6), (11, 9.4), (4, 9.4)], GUN, 0.5)
    plate(canvas, [(10, 2.4), (56, 2.4), (58, 4.4), (58, 11.6), (56, 13.6), (10, 13.6)], STEEL, 0.5)
    canvas.part(polygon(box(12.4, 4.4, 41.2, 7.2)), INK, roundness=0.6, base=0.35)
    plate(canvas, [(58, 6), (61, 7), (61, 9), (58, 10)], BRASS, 0.5)
    canvas.line([(61, 8), (66, 8)], PLATE[5], 1)
    for i in range(1, 8):
        canvas.dot(12.6 + i * 5, 12, STEEL[1])
    return double(canvas.picture(OUTLINE))


def eyes():
    """Two pictures as large as one of the player, white, for the light in the colour of the medicine and for its middle."""
    colour, middle = Image.new("RGBA", (40, 56)), Image.new("RGBA", (40, 56))
    x, y = EYE
    for i in range(8):  # The trail behind.
        colour.paste((255, 255, 255, 230 - i * 28), (x - 4 - i * 2, y - i // 3 * 2, x - 2 - i * 2, y + 2 - i // 3 * 2))
    colour.paste((255, 255, 255, 255), (x - 4, y, x + 6, y + 2))
    colour.paste((255, 255, 255, 255), (x - 2, y - 2, x + 4, y + 2))
    middle.paste((255, 255, 255, 255), (x, y - 2, x + 4, y + 2))
    return colour, middle


EYE = (20, 20)  # Where the front eye of the player is.


def glow():
    ys, xs = np.mgrid[0:64, 0:64]
    strength = np.clip(1 - np.hypot(xs - 31.5, ys - 31.5) / 32, 0, 1) ** 2
    return Image.fromarray(np.dstack([np.full((64, 64, 3), 255), strength * 255]).astype(np.uint8))


def export(mod):
    folder = mod + "/Art"
    os.makedirs(folder, exist_ok=True)
    pictures = {f"{name}{grade}": picture for grade in GRADES for name, picture in sheets(grade).items()}
    pictures.update(Chair=icon(), ChairTile=tile(), Bar=bar(), Glow=glow())
    pictures["ExoFrame"], pictures["SingularityCore"] = parts()
    pictures.update({name: sign(name) for name in SIGNS})
    pictures["Eyes"], pictures["EyesMiddle"] = eyes()
    for name, picture in pictures.items():
        picture.save(f"{folder}/{name}.png", optimize=True)


if __name__ == "__main__":
    if sys.argv[1] == "--preview":
        growth().save(sys.argv[2])
    else:
        export(sys.argv[1])
