"""Draws the goblin that digs (13 frames, one below the other, facing left as the game expects).

Frames: 0 stand, 1-6 walk, 7-11 swing the pickaxe (lift, high, down, hit, back), 12 in the air. GoblinDigger.cs uses the same numbers.
usage: goblin_digger.py MONSTERKIT_FOLDER
"""
import math
import os
import sys
from dataclasses import dataclass

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from goblin import BRASS, CLOTH, FAR_SKIN, HIDE, LEATHER, OUTLINE, SKIN, STEEL, WOOD, column
from shading import Canvas, limb, oval, polygon, ramp

ZOOM = 0.6
WIDTH, HEIGHT = 46, 36
GROUND = 57.5  # The soles.
MIDDLE = 41.0  # Of the body.
LAMP = ramp("#8a4a1c", "#e08a2c", "#ffd35e", "#fff6c4")
HELMET = ramp("#23283a", "#3c465e", "#5c6a84", "#8696ab", "#b4c2cf")
STONE = ramp("#2f2f42", "#50536a", "#7a7f92", "#a9afb9")


@dataclass
class Pose:
    lean: float = 6  # Forward is positive.
    drop: float = 0  # How far the hips are down.
    near: tuple = (0, 0)  # Where the feet are: forward, up.
    far: tuple = (0, 0)
    hand: tuple = (0, 0)  # The grip, seen from the shoulder: forward, up.
    aim: float = 138  # Where the pickaxe points: 0 is forward, 90 is up.
    smear: tuple = ()  # The arc that the head has just gone through.
    grin: bool = False
    ear: float = 0
    chips: bool = False


def frames():
    walk = []
    for i in range(6):
        t = i / 6 * 2 * math.pi
        step = lambda phase: (6.5 * math.cos(phase), max(0, 4 * math.sin(phase + math.pi)))
        walk.append(Pose(lean=9, drop=0.9 * math.cos(2 * t), near=step(t), far=step(t + math.pi), hand=(0, 0.8 * math.sin(2 * t)), aim=138 + 4 * math.sin(2 * t), ear=2 * math.sin(2 * t)))
    swing = [
        Pose(lean=-2, near=(4, 0), far=(-4, 0), hand=(7, 6), aim=86, ear=2),
        Pose(lean=-12, near=(5, 0), far=(-5, 0), hand=(1, 12), aim=122, grin=True, ear=5),
        Pose(lean=14, drop=1.5, near=(6, 0), far=(-6, 0), hand=(11, 4), aim=28, smear=(112, 40), grin=True, ear=-5),
        Pose(lean=24, drop=3.5, near=(7, 0), far=(-7, 0), hand=(11, -5), aim=-14, smear=(52, 0), grin=True, ear=-3, chips=True),
        Pose(lean=10, drop=1.5, near=(5, 0), far=(-5, 0), hand=(9, -2), aim=34, ear=1),
    ]
    air = Pose(lean=2, near=(4, 5), far=(-4, 2), hand=(0, 2), aim=132, ear=6)
    return [Pose(lean=5, near=(3, 0), far=(-3, 0)), *walk, *swing, air]


def draw(pose):
    canvas = Canvas(WIDTH, HEIGHT, ZOOM)
    turn = math.radians(pose.lean)
    hips = MIDDLE, GROUND - 9.5 + pose.drop

    def at(forward, up):
        """A place on the upper body: forward is left, up is from the hips."""
        return hips[0] - forward * math.cos(turn) - up * math.sin(turn), hips[1] + forward * math.sin(turn) - up * math.cos(turn)

    def to(start, degrees, length):
        return start[0] - math.cos(math.radians(degrees)) * length, start[1] - math.sin(math.radians(degrees)) * length

    def leg(foot, is_far):
        hip = hips[0] + (-1.2 if is_far else 0.8), hips[1]
        ankle = MIDDLE - foot[0] + (-1 if is_far else 1), GROUND - 2.2 - foot[1]
        knee = (hip[0] + ankle[0]) / 2 - 2.4, (hip[1] + ankle[1]) / 2 - 0.3
        canvas.part(limb([hip, knee, ankle], [6, 5, 3.8]), LEATHER[:4] if is_far else LEATHER, roundness=1.1, base=0.36 if is_far else 0.5)
        canvas.part(limb([(ankle[0] + 0.8, ankle[1] + 0.3), (ankle[0] - 3.4, ankle[1] + 0.7)], [4, 3]), HIDE[:3] if is_far else HIDE[:5], roundness=1, base=0.4)

    shoulder, far_shoulder = at(0.5, 9.5), at(3, 9.5)
    grip = shoulder[0] - pose.hand[0], shoulder[1] - pose.hand[1]
    end, second = to(grip, pose.aim, 17), to(grip, pose.aim, 4.6)

    def pickaxe():
        canvas.part(limb([to(grip, pose.aim, -4), end], [2.3, 2.1]), WOOD, roundness=0.7, edge=False, base=0.5)
        side = lambda along, across: to(to(grip, pose.aim, along), pose.aim - 90, across)
        blade = [side(14.4, 9.5), side(17.6, 5.5), side(19, 0), side(17.6, -5.5), side(14.4, -9.5), side(15.4, -4.5), side(16, 0), side(15.4, 4.5)]
        canvas.part(polygon(blade), STEEL, roundness=0.8, base=0.62)
        canvas.part(limb([side(17, 1.4), side(17, -1.4)], [3.6, 3.6]), BRASS[:4], roundness=0.8)

    def arm(start, hand, colors, widths):
        middle = (start[0] + hand[0]) / 2 + 1.0, (start[1] + hand[1]) / 2 + 2.2
        canvas.part(limb([start, middle, hand], widths), colors, roundness=1.1, base=0.55)

    if pose.smear:
        start, stop = pose.smear
        turns = [start + (stop - start) * i / 9 for i in range(10)]
        canvas.part(polygon([to(grip, a, 20) for a in turns] + [to(grip, a, 20 - 5.5 * i / 9) for i, a in reversed(list(enumerate(turns)))]), STEEL[2:], roundness=0.6, edge=False, base=0.8)
    is_behind = pose.aim > 100  # Over the shoulder.
    if is_behind:
        pickaxe()
    arm(far_shoulder, second, FAR_SKIN, [3.6, 3, 3])
    leg(pose.far, True)

    # A sack of stones on the back.
    canvas.part(oval(*at(-6, 5), 4, 4.6), HIDE[:5], roundness=1.8, base=0.46)
    canvas.part(oval(*at(-6, 9.4), 2.2, 1.7), STONE, roundness=1)
    leg(pose.near, False)

    # The body: jacket, apron, belt.
    canvas.part(limb([at(0, 0.5), at(0.4, 5), at(0.8, 9)], [9.4, 10.6, 9]), CLOTH[:5], roundness=2, base=0.44)
    canvas.part(polygon([at(4.8, 9), at(5.6, 4), at(5.2, -2.6), at(0.2, -3.2), at(0.6, 8.4)]), LEATHER, roundness=1.4, base=0.6)
    canvas.line([at(5.4, 2.2), at(-4.6, 2)], LEATHER[1], 2)
    canvas.part(oval(*at(2.4, 2.1), 1.5, 1.5), BRASS, roundness=0.7)

    # The head.
    head = at(3, 15.6)
    tilt = turn * 0.4
    face = lambda forward, up: (head[0] - forward * math.cos(tilt) - up * math.sin(tilt), head[1] + forward * math.sin(tilt) - up * math.cos(tilt))
    droop = pose.ear * 0.35
    canvas.part(limb([face(1.5, -3.6), face(5, -4.4 - pose.grin)], [5.4, 3.6]), SKIN[:5], roundness=1.1, base=0.42)
    canvas.part(oval(*face(0, 0), 6.6, 6), SKIN, roundness=2, base=0.56)
    if pose.grin:
        canvas.line([face(2, -3.8), face(6.4, -4.2)], (74, 18, 36), 1.7)
    canvas.part(polygon([face(4.6, 0.6), face(9, -0.4), face(12.4, -3), face(10.6, -4), face(7, -3), face(4, -2.8)]), SKIN, roundness=1.1, base=0.62)
    canvas.dot(*face(2.6, 0), (255, 232, 120))  # The eye.
    canvas.dot(*face(4.3, 0), (170, 20, 34))
    ear = canvas.part(polygon([face(-1.6, 0.8), face(-7, 3.4 + droop), face(-14.4, 4.4 + droop * 1.4), face(-9.6, -0.4 + droop), face(-4, -3)]), SKIN, roundness=1.3, base=0.6)
    canvas.line([face(-4, 0), face(-9.6, 2 + droop)], (150, 84, 88), 1.2, ear)

    # A small dented helmet with a burning candle.
    canvas.part(polygon([face(5.8, 3), face(4.6, 6.4), face(1, 8), face(-3, 7.4), face(-5.8, 5), face(-6.4, 2.8)]), HELMET, roundness=1.8, base=0.5)
    canvas.line([face(7.6, 3), face(-6.6, 2.7)], BRASS[1], 1.7)
    canvas.dot(*face(6.4, 3), BRASS[3])
    canvas.dot(*face(4.6, 3), BRASS[3])
    canvas.part(oval(*face(5.6 - droop * 0.4, 7.2), 1.4, 2.6), LAMP, roundness=0.8, edge=False, base=0.6)

    if not is_behind:
        pickaxe()
    arm(shoulder, grip, SKIN, [4.4, 3.6, 3.2])
    canvas.part(oval(*shoulder, 2.8, 2.6), CLOTH, roundness=1)
    canvas.part(oval(*grip, 2, 1.9), LEATHER, roundness=0.8, base=0.6)
    if pose.chips:
        for x, y in ((9, 47), (6, 54), (13, 55), (3, 49), (11, 41)):
            canvas.dot(x, y, STONE[3])
    return canvas.picture(OUTLINE)


if __name__ == "__main__":
    column([draw(pose) for pose in frames()]).save(os.path.join(sys.argv[1], "Examples/Goblins/GoblinDigger.png"))
