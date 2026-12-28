"""Draws the flying goblin (23 pictures, one below the other, facing left as the game expects) and the mages' hex bolt.

Pictures: 0-5 hover, 6-9 windup, 10-12 dive, 13-15 recover. Windup and dive have no near arm; it is in 16-19 for the windup and in 20-22 for the three thirds of a swing in the dive.
GoblinGlider.cs uses the same numbers, and the pitch and bob of the windup. The sword is not here: the game puts its own into the hand, see MonsterKit/Game/ToolInHand.cs.
usage: goblin.py MONSTERKIT_FOLDER
"""
import math
import os
import sys
from dataclasses import dataclass

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from decorations import color
from shading import Canvas, limb, oval, polygon, ramp

# At this size details below two pixels turn into noise: the outline, large areas of light and a few accents must do the work.
# Vanilla goblins are about 30 x 46 pixels in the game (15 x 23 here), a harpy with open wings at most 90 x 58.
ZOOM = 0.6
WIDTH, HEIGHT = 40, 38
OUTLINE = (24, 15, 28)
SKIN = ramp("#22382f", "#36584a", "#4f7d57", "#73a566", "#a0cc7e", "#d3f0a4")
FAR_SKIN = ramp("#1c2e2b", "#2a463e", "#3b604b", "#527c56", "#6f9a64")
HIDE = ramp("#3a1c1c", "#5f3127", "#874a33", "#ad6a42", "#cf9159", "#edc088")
FAR_HIDE = ramp("#2b1619", "#442420", "#5f3529", "#7b4a33", "#94613f")
LEATHER = ramp("#24151a", "#3c2424", "#583630", "#774d3c", "#9c6d4e", "#c39668")
CLOTH = ramp("#3f1022", "#6d1b2c", "#9e2b34", "#cf4a40", "#ee7a56", "#ffb585")
WOOD = ramp("#2e1c18", "#553522", "#805633", "#ad7f4c", "#d8b077")
BRASS = ramp("#4f2c16", "#8c5420", "#c98b30", "#f2c65a", "#fff3b4")
# The face, the arms and the build follow the goblins of the game: a large upright head, a short snout, an ear that points up and back, thick lower arms, three muted greens.
BODY_SKIN = ramp("#26402f", "#3f6440", "#5d8150", "#7c9d5b", "#aac673")
FACE = {letter: ramp(code)[0] for letter, code in dict(a="#3f6440", b="#7c9d5b", c="#aac673", y="#ecdc78", m="#22302c", w="#e4dcc0").items()}
HEAD = """
....bbbbbb...
...bbbbbbbb..
...byybbbabb.
..bbmybbbabb.
bcbbbbbbbbba.
ccccbbbbbaba.
.a.aammmbaa..
....abbbaa...
.....aaaa....
"""
GRIN = """
....bbbbbb...
...bbbbbbbb..
...byybbbabb.
..bbmybbbabb.
bcbbbbbbbbba.
ccccbbbbbaba.
.a.mwmwmmaa..
...ammmmma...
....abbbaa...
"""
EAR = """
....cc
.cccb.
ccbab.
cbaab.
.bab..
"""
GLASS = ramp("#0f3f52", "#1c7f8c", "#4fd2c4", "#c9fff0")


def put_head(canvas, place, grin=False, droop=0):
    """`place` is the middle of the head, in the units of the shapes. The head never turns, only the body does, as in the game."""
    x, y = round(place[0] * canvas.zoom) - 7, round(place[1] * canvas.zoom) - 4
    canvas.stamp(x, y, GRIN if grin else HEAD, FACE, BODY_SKIN[0])
    put_ear(canvas, place, droop)


def put_ear(canvas, place, droop=0):
    x, y = round(place[0] * canvas.zoom) + 1, round(place[1] * canvas.zoom) - 4 - round(droop * 0.4)
    canvas.stamp(x, y, EAR, FACE, BODY_SKIN[0])


@dataclass
class Pose:
    wing: float = 40  # Angle of the wing's arm: 90 is straight up, negative is down.
    spread: float = 1.0  # 0 is folded, 1 is wide open.
    pitch: float = 14  # Head down is positive.
    bob: float = 0
    legs: float = 0  # Positive swings them forward.
    kick: float = 0  # Difference between the legs.
    arm: float = -35  # Direction of the near arm, relative to the body: 0 is forward, 90 is up.
    bend: float = 40
    scarf: float = 0  # Phase of its wave.
    wind: float = 0.4  # How straight the scarf flies.
    grin: float = 0.2
    glint: int = 0
    ear: float = 0


def frames():
    hover = []
    for i in range(6):
        t = i / 6 * 2 * math.pi
        beat = math.cos(t)  # Up at the start; the body sinks while the wings rise.
        hover.append(Pose(wing=22 + 46 * beat, spread=0.88 + 0.12 * math.sin(t + 0.6), bob=-1.7 * math.sin(t), pitch=14 + 2 * math.sin(t), kick=2.0 * math.sin(t + 1), scarf=t, ear=3 * math.sin(t), arm=-35 + 4 * math.sin(t)))
    windup = [
        Pose(wing=52, pitch=2, bob=-1, legs=10, arm=30, bend=50, scarf=0.8, grin=0.4),
        Pose(wing=68, pitch=-12, bob=-2, legs=22, arm=62, bend=52, scarf=1.8, wind=0.3, grin=0.7, ear=4),
        Pose(wing=74, spread=1.08, pitch=-20, bob=-3, legs=30, arm=74, bend=52, scarf=2.8, wind=0.2, grin=1, glint=1, ear=7),
        Pose(wing=78, spread=1.1, pitch=-22, bob=-3, legs=32, arm=78, bend=54, scarf=3.8, wind=0.2, grin=1, glint=2, ear=8),
    ]
    dive = [Pose(wing=16 + w, spread=0.2 + s, pitch=30, bob=1, legs=-16, kick=k, arm=26, bend=14, scarf=p, wind=1, grin=1, glint=1, ear=-8) for w, s, k, p in ((0, 0, 0.6, 0), (4, 0.05, -0.6, 2.1), (-3, 0.02, 0.2, 4.2))]
    recover = [
        Pose(wing=62, spread=1.12, pitch=-14, bob=1, legs=40, arm=-20, bend=30, scarf=1, wind=0.1, grin=0.3, ear=9),
        Pose(wing=8, spread=1.05, pitch=-4, bob=-1, legs=26, arm=-40, bend=40, scarf=2.4, wind=0.2, ear=5),
        Pose(wing=-26, spread=0.9, pitch=6, bob=-2, legs=12, arm=-40, bend=42, scarf=4, wind=0.3, ear=1),
    ]
    return hover + windup + dive + recover


def draw_wing(canvas, root, pose, far):
    """Three wooden fingers on an arm, with patched hide between them, tied with rope."""
    size = 0.88 if far else 1
    lift = pose.wing + (9 if far else 0)
    hide, turn = (FAR_HIDE if far else HIDE), math.radians
    elbow = root[0] + math.cos(turn(lift)) * 11 * size, root[1] - math.sin(turn(lift)) * 11 * size
    tips = []
    for share, length in ((0, 21), (0.5, 20.5), (1, 17)):
        angle = turn(lift - 14 - share * 74 * pose.spread)
        tips.append((elbow[0] + math.cos(angle) * length * size, elbow[1] - math.sin(angle) * length * size))
    tail = root[0] + 8, root[1] + 5
    corners = tips + [tail]
    for n in range(3):
        a, b = corners[n], corners[n + 1]
        center = elbow if n < 2 else ((elbow[0] + root[0]) / 2, (elbow[1] + root[1]) / 2)
        edge = []
        for i in range(9):  # The free edge sags.
            t = i / 8
            sag = 0.34 * math.sin(math.pi * t)
            x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
            edge.append((x + (center[0] - x) * sag, y + (center[1] - y) * sag))
        shape = [elbow] + edge + ([root] if n == 2 else [])
        ys, xs = canvas.grid()
        distance = np.hypot(ys - elbow[1], xs - elbow[0])
        folds = 0.24 - distance * 0.017 - 0.1 * n  # Light at the arm, dark at the free edge.
        canvas.part(polygon(shape), hide, roundness=1.6, contrast=0.6, detail=folds, base=0.56)
        if far:
            continue
        if n == 0:  # A sewn patch.
            at = lambda u, v: (elbow[0] + (a[0] - elbow[0]) * u + (b[0] - elbow[0]) * v, elbow[1] + (a[1] - elbow[1]) * u + (b[1] - elbow[1]) * v)
            canvas.part(polygon([at(0.3, 0.14), at(0.64, 0.1), at(0.56, 0.42), at(0.24, 0.44)]), CLOTH[:5], roundness=1.5, contrast=0.6, edge=False, base=0.4)
    wood = WOOD[:4] if far else WOOD
    for tip in tips:
        canvas.part(limb([elbow, tip], [2.0, 1.6]), wood, roundness=0.7, edge=False, base=0.2)
    canvas.part(limb([root, elbow], [3.4, 2.6]), wood, roundness=0.9, base=0.5)
    if not far:
        canvas.part(oval(*elbow, 1.7, 1.7), BRASS, roundness=0.8)


def draw_scarf(canvas, neck, pose):
    for number, length in ((1, 20), (0, 25)):
        points = []
        for i in range(8):
            t = i / 7
            wave = math.sin(pose.scarf - t * 5 + number * 1.1) * (1 - pose.wind * 0.7) * 3.2 * t
            points.append((neck[0] + t * length, neck[1] - 6 * t - pose.wind * 3 * t + (1 - pose.wind) * 5 * t * t + wave + number * 1.6))
        canvas.part(limb(points, [2.6, 3, 3.2, 3.2, 3, 2.8, 2.4, 1.4]), CLOTH[:5] if number else CLOTH, roundness=0.9, base=0.42 if number else 0.52)


# Where the hand is on the body while the game swings a sword: up and behind the head, up in front, straight ahead. Forward, up.
HANDS = [(-1.5, 6.8), (6.6, 10.4), (10.9, -7.9)]


def draw(pose, body=True, near_arm=True, holds=None):
    """`holds` is a place in HANDS, for an arm that swings."""
    canvas = Canvas(WIDTH, HEIGHT, ZOOM)
    turn = math.radians(pose.pitch)
    chest = np.array([27.0, 36.0 + pose.bob])

    def at(forward, up):
        """A place on the body: forward is left."""
        return chest[0] - forward * math.cos(turn) - up * math.sin(turn), chest[1] + forward * math.sin(turn) - up * math.cos(turn)

    def reach(start, degrees, length):
        angle = math.radians(degrees) - turn
        return start[0] - math.cos(angle) * length, start[1] - math.sin(angle) * length

    def leg(far):
        side = -1 if far else 1
        hip = at(-7.5, -2.2 + (0.8 if far else 0))
        knee = reach(hip, 205 + pose.legs * 1.5 + side * pose.kick * 5, 6)
        foot = reach(knee, 176 + pose.legs * 1.1 - side * pose.kick * 9, 6)
        canvas.part(limb([hip, knee, foot], [5.2, 3.8, 2.8]), FAR_SKIN if far else BODY_SKIN, roundness=1.1)
        toe = reach(foot, 250 + pose.legs * 0.8, 3.6)
        canvas.part(limb([foot, toe], [3.8, 2.6]), LEATHER[:5] if far else LEATHER, roundness=1)

    shoulder = at(3.2, 1.0)

    def arm():
        elbow = reach(shoulder, pose.arm - 24, 5.6)
        wrist = reach(elbow, pose.arm + pose.bend - 24, 5.4)
        if holds:
            wrist = at(*holds)
            elbow = (shoulder[0] + wrist[0]) / 2 + 1, (shoulder[1] + wrist[1]) / 2 + 2
        canvas.part(limb([shoulder, elbow, wrist], [4.6, 5, 4.4]), BODY_SKIN, roundness=1.1, base=0.55)
        canvas.part(limb([((elbow[0] + wrist[0]) / 2, (elbow[1] + wrist[1]) / 2), wrist], [4.8, 4.4]), LEATHER, roundness=1)
        canvas.part(oval(*wrist, 2.4, 2.3), BODY_SKIN, roundness=0.8)

    if not body:
        arm()
        return canvas.soft_picture()
    draw_wing(canvas, at(-2.5, 3.6), pose, True)
    draw_scarf(canvas, at(4, 7), pose)
    leg(True)
    far_hand = reach(reach(at(3.5, -1), -60, 5), -10, 4.5)
    canvas.part(limb([at(3.5, -1), reach(at(3.5, -1), -60, 5), far_hand], [3.4, 2.8, 2.8]), FAR_SKIN, roundness=1)

    # Trousers, vest, belt with a pouch, harness.
    canvas.part(limb([at(-3, -0.6), at(-8, -1.8)], [8, 6.4]), LEATHER[:5], roundness=1.6)
    canvas.part(limb([at(5.2, 0.6), at(0, 0.4), at(-4, -0.4)], [9.2, 10, 8]), LEATHER, roundness=2, base=0.52)
    canvas.line([at(-3.8, 4), at(-4.6, -5)], CLOTH[3], 2.2)
    canvas.line([at(-4.6, 4), at(-5.4, -5)], CLOTH[1], 0.8)
    canvas.part(oval(*at(-4.2, -1.2), 1.5, 1.5), BRASS, roundness=0.7)
    canvas.part(oval(*at(-1.6, -4.4), 2.3, 2.1), HIDE[:5], roundness=1)
    leg(False)

    # Head.
    head = at(10.2, 4.6)
    face = lambda forward, up: (head[0] - forward * math.cos(turn * 0.55) - up * math.sin(turn * 0.55), head[1] + forward * math.sin(turn * 0.55) - up * math.cos(turn * 0.55))
    canvas.part(limb([at(6, 2), head], [5, 5]), BODY_SKIN[:4], roundness=1.4, base=0.36)
    droop = pose.ear * 0.25
    put_head(canvas, head, pose.grin > 0.5, droop)
    # Bandana with a knot, goggles on a strap. They stay level with the head.
    up = lambda forward, height: (head[0] - forward, head[1] - height)
    canvas.part(polygon([up(6.5, 4.4), up(5, 7.4), up(1, 9.2), up(-4, 8), up(-6.6, 4.8), up(-1, 5.2)]), CLOTH, roundness=1.5, base=0.55)
    canvas.part(oval(*up(4.2, 2.6), 3.2, 2.8), BRASS, roundness=1)
    canvas.part(oval(*up(4.4, 2.5), 2.2, 1.9), GLASS, roundness=0.9, edge=False, base=0.45)
    canvas.dot(*up(5, 3.2), (255, 255, 255))
    if pose.glint:
        for step in range(1, 2 * pose.glint + 1, 2):
            for dx, dy in ((step, 0), (-step, 0), (0, step), (0, -step)):
                canvas.dot(*up(5 + dx, 3.2 + dy), (214, 255, 244) if step == 1 else (120, 226, 210))

    if near_arm:
        arm()
    draw_wing(canvas, at(-1.2, 4.4), pose, False)
    canvas.part(oval(*at(-1.2, 4.2), 2, 2), BRASS, roundness=0.8)  # Where the wing is fixed to the harness.
    put_ear(canvas, head, droop)
    return canvas.soft_picture()


def pictures():
    poses = frames()
    windup, dive = poses[6:10], poses[10]
    bodies = [draw(pose, near_arm=not 6 <= i < 13) for i, pose in enumerate(poses)]
    return bodies + [draw(pose, body=False, holds=HANDS[0]) for pose in windup] + [draw(dive, body=False, holds=hand) for hand in HANDS]


def bolt(turn):
    image = Image.new("RGBA", (13, 13))
    draw = ImageDraw.Draw(image)
    draw.ellipse([1, 1, 11, 11], fill=color("#5a1f8c"))
    draw.ellipse([2, 2, 10, 10], fill=color("#a03ce0"))
    draw.ellipse([4, 4, 8, 8], fill=color("#f0a8ff"))
    draw.rectangle([5, 5, 7, 7], fill=color("#ffffff"))
    for i in range(3):
        angle = turn + i * 2.094
        draw.line([(6 + math.cos(angle) * 3, 6 + math.sin(angle) * 3), (6 + math.cos(angle + 0.9) * 6, 6 + math.sin(angle + 0.9) * 6)], fill=color("#e070ff"))
    return image


def column(pictures):
    sheet = Image.new("RGBA", (pictures[0].width, pictures[0].height * len(pictures)))
    for i, picture in enumerate(pictures):
        sheet.paste(picture, (0, i * picture.height))
    return sheet.resize((sheet.width * 2, sheet.height * 2), Image.NEAREST)


if __name__ == "__main__":
    folder = os.path.join(sys.argv[1], "Examples/Goblins")
    os.makedirs(folder, exist_ok=True)
    column(pictures()).save(f"{folder}/GoblinGlider.png")
    column([bolt(i * 0.52) for i in range(4)]).save(f"{folder}/HexBolt.png")
