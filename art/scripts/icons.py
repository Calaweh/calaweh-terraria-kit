"""Draws mod icons in the manner of good icons for this game: one big subject that fills the picture, rays of a single hue behind it,
a heavy dark outline, many tones, and a metal frame in a colour of its own for each mod. 40 x 40, then doubled.

usage: icons.py OUTPUT_FOLDER [NAME ...]
"""
import math
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from goblin import BRASS, CLOTH, GLASS, LEATHER, SKIN
from shading import Canvas, limb, oval, polygon, ramp

SIZE = 40
INK = (16, 9, 20)
GOLD = ramp("#4a2413", "#8a4d1c", "#c98a2a", "#f3c64f", "#fff2a8")
SILVER = ramp("#262b42", "#4a5674", "#7d8dab", "#b9c8da", "#f3faff")
BLADE = ramp("#22304f", "#46618a", "#7ba0c0", "#b8dbe6", "#f2ffff")
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16 - 0.47
rgb = lambda text: tuple(int(text[i:i + 2], 16) for i in (1, 3, 5))
ys, xs = np.mgrid[0:SIZE, 0:SIZE] + 0.5


def rays(colors, x, y, count=11, turn=0.0, reach=25):
    """`colors` from dark to bright. Bright in the middle, dark at the edge, with rays that alternate; mixed in a fixed pattern of dots."""
    away = np.hypot(xs - x, ys - y) / reach
    ray = np.sin(np.arctan2(ys - y, xs - x) * count + turn) > 0
    level = (1 - away) * (len(colors) - 1) + ray * 0.7 + BAYER[ys.astype(int) % 4, xs.astype(int) % 4] * 0.8
    return colors[np.clip(level.round().astype(int), 0, len(colors) - 1)].copy()


def lay(back, canvas, outline=INK):
    top = np.array(canvas.picture(outline), float)
    there = top[..., 3] > 0
    back[there] = top[there, :3]


def toward(colors, other, share):
    """The same thing further away: closer to the colour of the air."""
    return colors * (1 - share) + np.array(rgb(other)) * share


def grain(seed, strength):
    return (np.random.default_rng(seed).random((SIZE, SIZE)) - 0.5) * strength


def frame(back, metal, gem):
    """A band of metal with light from the upper left, and plates with a stone on the corners."""
    edge = np.minimum(np.minimum(xs, SIZE - xs), np.minimum(ys, SIZE - ys)).astype(int)
    lit = (xs + ys) < SIZE
    side_x, side_y = np.minimum(xs, SIZE - xs).astype(int), np.minimum(ys, SIZE - ys).astype(int)
    alpha = np.full((SIZE, SIZE), 255)
    for y in range(SIZE):
        for x in range(SIZE):
            e, a, b = edge[y, x], side_x[y, x], side_y[y, x]
            color = None
            if e in (0, 3):
                color = INK
            elif e in (1, 2):
                color = metal[4 if e == 1 else 3] if lit[y, x] else metal[2 if e == 1 else 1]
                if e == 1 and (x * 7 + y * 5) % 23 == 0:
                    color = metal[2]
            if a + b < 10 and e > 0 and max(a, b) < 7:  # The plate.
                rim = a + b == 9 or max(a, b) == 6
                color = INK if rim else metal[4] if e == 1 and lit[y, x] else metal[3] if a + b < 6 else metal[2]
                if (a, b) in ((2, 2), (3, 2), (2, 3), (3, 3)):
                    color = gem[3] if (x + y) % 40 < 5 or (a, b) == (2, 2) else gem[2]
                elif max(a, b) <= 4 and min(a, b) >= 1 and e > 0 and max(abs(a - 2.5), abs(b - 2.5)) < 2:
                    color = metal[0]
            if a + b < 2:
                alpha[y, x] = 0
            elif a + b == 2 and e == 0 or e == 0:
                color = INK
            if color is not None:
                back[y, x] = color
    return np.dstack([back, alpha])


def goblin_front(back, x, y, zoom, share, air, cloth=CLOTH, outline=INK):
    """A head seen from the front, `share` hidden by the air in front of it."""
    c = Canvas(SIZE, SIZE, zoom)
    x, y = x / zoom, y / zoom
    skin = toward(SKIN, air, share)
    red = toward(cloth, air, share)
    c.part(limb([(x - 7, y + 14), (x + 7, y + 14)], [13, 13]), toward(LEATHER, air, share), roundness=1.8)
    c.part(polygon([(x - 5.6, y + 5), (x + 5.6, y + 5), (x + 7, y + 9), (x, y + 11.6), (x - 7, y + 9)]), red[:5], roundness=1.2)
    for side in (-1, 1):
        ear = c.part(polygon([(x + side * 4, y - 3.6), (x + side * 9, y - 5.4), (x + side * 15, y - 9), (x + side * 11.4, y - 0.4), (x + side * 5, y + 3.4)]), skin, roundness=1.4, base=0.6 if side < 0 else 0.44)
        c.line([(x + side * 6.4, y - 0.8), (x + side * 12, y - 5.6)], toward(np.array([[128, 58, 70.0]]), air, share)[0], 1.5, ear)
    c.part(polygon([(x - 7.6, y - 3), (x + 7.6, y - 3), (x + 6.8, y + 3), (x + 3.4, y + 8), (x - 3.4, y + 8), (x - 6.8, y + 3)]), skin, roundness=2.4, base=0.55)
    c.part(polygon([(x - 8, y - 2), (x - 6.4, y - 7.4), (x, y - 9.6), (x + 6.4, y - 7.4), (x + 8, y - 2), (x, y - 3.8)]), red, roundness=2, base=0.56)
    dark = skin[0] * 0.55
    glow = np.array(rgb("#ffd23c")) * (1 - share * 0.35)
    for side in (-1, 1):
        c.part(polygon([(x + side * 1.2, y + 0.8), (x + side * 6.4, y - 2.2), (x + side * 6, y + 1.8), (x + side * 2.2, y + 2.4)]), np.array([dark, dark]), edge=False)
        c.line([(x + side * 2.6, y + 1), (x + side * 5, y + 0.2)], glow, 1.5)
        if zoom > 0.85:
            c.dot(x + side * 3.1 - 0.5, y + 0.6, (200, 40, 30))
    c.part(polygon([(x - 1.2, y - 1), (x + 1.2, y - 1), (x + 2.2, y + 3.6), (x, y + 4.6), (x - 2.2, y + 3.6)]), skin, roundness=0.9, base=0.66)
    if zoom > 0.6:
        c.line([(x - 3.6, y + 6), (x + 3.6, y + 6)], dark, 1.5)
        for tooth in (-2.8, -0.6, 1.8):
            c.dot(x + tooth, y + 5.8, toward(np.array([[255, 246, 214.0]]), air, share)[0])
    lay(back, c, outline)


HEADS = {  # Goblins against the light. e: eyes. The last row goes on to the bottom of the picture.
    "small": ("#.....#", "##.#.##", "#######", ".#e#e#.", ".#####.", "..###..", ".#####.", "#######"),
    "middle": ("#.........#", "##..###..##", "###########", ".#########.", "..#e###e#..", "..##e#e##..", "...#####...", "....###....", "..#######..", ".#########."),
    "large": ("#...............#", "##....#####....##", "###..#######..###", ".####.......####.".replace(".......", "#######"), ".###############.", "..#############..", "....#e#####e#....",
              "....#ee###ee#....", "....###e#e###....", "....#########....", ".....#######.....", "......#####......", ".......###.......", "....#########....", "..#############..", ".###############."),
}


def shadow(back, x, y, size, color, rim, eyes):
    """`x` is the middle, `y` the tip of the ears."""
    rows = HEADS[size]
    left = x - len(rows[0]) // 2
    for row in range(SIZE - y):
        text = rows[min(row, len(rows) - 1)]
        above = rows[min(row, len(rows) - 1) - 1] if 0 < row < len(rows) else "." * len(text) if row == 0 else text
        for i, mark in enumerate(text):
            if mark != "." and 0 <= left + i < SIZE:
                back[y + row, left + i] = rgb(eyes if mark == "e" else rim if above[i] == "." else color)


def monster_kit():
    back = rays(ramp("#1d1233", "#2c1b4b", "#3d2763", "#51367d", "#684a96"), 21, 19)
    shadow(back, 10, 7, "large", "#170c28", "#8a63b8", "#ff5a3c")  # His people.
    shadow(back, 27, 5, "large", "#170c28", "#8a63b8", "#ff5a3c")
    c = Canvas(SIZE, SIZE)
    hx, hy = 20.5, 24
    at = lambda a, b: (hx - a, hy - b)
    c.part(limb([at(9, -18), at(-2, -14), at(-14, -18)], [12, 14, 14]), LEATHER, roundness=2.2, detail=grain(3, 0.22))
    c.part(polygon([at(6, -9), at(-8, -7), at(-12, -13), at(-2, -14), at(5, -14)]), CLOTH, roundness=1.5)
    c.part(limb([at(-1, -5), at(6, -7.8)], [11, 5.4]), SKIN[:5], roundness=1.7, base=0.42, detail=grain(4, 0.16))
    c.part(oval(*at(-0.4, 0), 10, 9), SKIN, roundness=2.8, base=0.5, detail=grain(5, 0.2))
    c.line([at(9, -5), at(4.6, -6.4), at(-1, -4.4)], (54, 12, 30), 2.4)
    for a, b in ((7.4, -5.2), (4.8, -5.8), (2, -5.2)):
        c.dot(*at(a, b), (255, 246, 214))
    for b in (-7, -8):
        c.dot(*at(5.8, b), (255, 246, 214))
    c.line([at(-0.6, -2.6), at(1.4, -5)], SKIN[1], 0.8)
    c.part(polygon([at(6, 2), at(11.6, -0.2), at(15.6, -5.6), at(12.6, -5.8), at(6, -3.6)]), SKIN, roundness=1.5, base=0.6)
    c.dot(*at(11.4, -4.4), SKIN[0])
    c.dot(*at(8.6, 0), SKIN[2])
    c.part(polygon([at(9, 3.4), at(7.4, 7.4), at(2, 10), at(-4.6, 9.4), at(-10, 5), at(-10.4, 1.6), at(0, 4.2)]), CLOTH, roundness=2.2, base=0.54, detail=grain(6, 0.12))
    for a, b in ((4, 7), (-1, 7.4), (-6, 6)):
        c.dot(*at(a, b), (255, 214, 160))
    ear = c.part(polygon([at(-2.4, 2.6), at(-8, 7.6), at(-15.6, 12.4), at(-12.8, 4.4), at(-6.6, -3.6), at(-3, -2.6)]), SKIN, roundness=1.7, base=0.57)
    c.line([at(-5, 1), at(-9, 5), at(-12.6, 9)], (138, 66, 78), 2, ear)
    c.line([at(-5.4, 0), at(-9.4, 3.6)], (92, 40, 60), 0.9, ear)
    c.part(oval(*at(-7, -4.8), 1.7, 1.9), GOLD, roundness=0.7)
    c.line([at(8, 1.8), at(-3, 2.4)], LEATHER[0], 2.2)
    c.part(oval(*at(4.4, 0.8), 4.5, 4.3), GOLD, roundness=1.3)
    c.part(oval(*at(4.4, 0.8), 3, 2.8), GLASS, roundness=1.1, edge=True, base=0.45)
    for a, b in ((5.6, 2), (4.6, 2), (5.6, 1)):
        c.dot(*at(a, b), (255, 255, 255))
    lay(back, c)
    return frame(back, GOLD, ramp("#3a0d18", "#8a1f2b", "#d83a3a", "#ff9a7a"))


def crowd_kit():
    back = rays(ramp("#8a2f2a", "#b84a2e", "#e07a36", "#f7b050", "#ffe08a", "#fffbe0"), 20, 9, 9, reach=20)
    for x in (4, 12, 20, 28, 36):
        shadow(back, x, 8 + x // 4 % 2, "small", "#a8452e", "#a8452e", "#fff0a8")
    for x in (8, 20, 32):
        shadow(back, x, 14, "middle", "#6a2230", "#6a2230", "#ffd84a")
    for x in (3, 37):
        shadow(back, x, 19, "middle", "#34101f", "#7a3038", "#ffb02c")
    for x in (8, 32):
        goblin_front(back, x, 33, 0.6, 0.3, "#30101c")
    goblin_front(back, 20, 28, 0.9, 0, "#000000")
    return frame(back, ramp("#3a1414", "#702a1c", "#ad5226", "#e6903c", "#ffd98a"), ramp("#3b2a08", "#8a6a14", "#f0c030", "#fff3a0"))


def sword(angle, pivot):
    turn = math.radians(angle)
    along = lambda a, b: (pivot[0] + math.cos(turn) * a + math.sin(turn) * b, pivot[1] - math.sin(turn) * a + math.cos(turn) * b)
    blade = [along(6, -2.7), along(24, -2.5), along(29.5, 0), along(24, 2.5), along(6, 2.7)]
    return along, blade


def draw_sword(back, angle, pivot):
    along, blade = sword(angle, pivot)
    c = Canvas(SIZE, SIZE)
    c.part(limb([along(-5, 0), along(5, 0)], [3, 3]), LEATHER, roundness=0.9)
    for a in (-3, -0.6, 1.8):
        c.line([along(a, -1.4), along(a + 1, 1.4)], LEATHER[4], 0.8)
    c.part(oval(*along(-6.4, 0), 2.4, 2.4), GOLD, roundness=0.9)
    c.part(polygon(blade), BLADE, roundness=1.2, base=0.6)
    c.part(polygon([along(6, 0), along(28.6, 0), along(24, 2.3), along(6, 2.5)]), BLADE[:4], roundness=0.8, edge=False, base=0.28)
    c.line([along(8, 0), along(23, 0)], BLADE[0], 0.8)
    c.line([along(7, -1.9), along(24, -1.7)], BLADE[4], 0.9)
    c.part(limb([along(6.6, -6), along(5, -3), along(5, 3), along(6.6, 6)], [2.4, 3.2, 3.2, 2.4]), GOLD, roundness=1)
    c.part(oval(*along(5.2, 0), 2, 2), ramp("#4a0d1c", "#a82034", "#f04848", "#ffb0a0"), roundness=0.8)
    lay(back, c)


def action_kit():
    back = rays(ramp("#0d1836", "#13264f", "#1b386c", "#265090", "#3a70b4"), 20, 20, 10, 0.4)
    pivot = 10.5, 29.5
    for angle, color in ((126, "#2d5c9e"), (102, "#4a90cc")):  # Where it has just been.
        along, blade = sword(angle, pivot)
        c = Canvas(SIZE, SIZE)
        tone = np.array([rgb(color), rgb(color)], float)
        c.part(polygon(blade), tone, edge=False)
        c.part(limb([along(5, -5), along(5, 5)], [2.4, 2.4]), tone, edge=False)
        there = c.pixels[..., 3] > 0
        back[there] = c.pixels[there, :3]
    away = np.hypot(xs - pivot[0], ys - pivot[1])
    angle = np.degrees(np.arctan2(pivot[1] - ys, xs - pivot[0]))
    share = np.clip((118 - angle) / 72, 0, 1) ** 0.8
    for outer, thick, color in ((29.5, 11.5, "#1f9ad0"), (29.5, 8.5, "#66e0f0"), (28.6, 5, "#e8ffff")):
        back[(angle < 118) & (angle > 44) & (away < outer) & (away > outer - thick * share)] = rgb(color)
    draw_sword(back, 44, pivot)
    for x, y, long in ((32, 7, 2), (15, 7, 1), (33, 24, 1), (26, 32, 1)):
        for step in range(long + 1):
            for dx, dy in ((step, 0), (-step, 0), (0, step), (0, -step)):
                back[y + dy, x + dx] = (255, 255, 255) if step < long else rgb("#9fefff")
    return frame(back, SILVER, ramp("#0d3a4a", "#157a98", "#36c8e0", "#c8ffff"))


def class_kit():
    back = rays(ramp("#0c2a2c", "#12403e", "#1b5c52", "#2a7d68", "#46a383"), 20, 20, 10, 0.5)
    c = Canvas(SIZE, SIZE)
    c.part(oval(20, 20.5, 12.8, 12.8), GOLD, roundness=1.6)  # The shield.
    wood = c.part(oval(20, 20.5, 10.4, 10.4), ramp("#2e1420", "#5a1f30", "#8c2c3c", "#bc4448", "#e46e5a"), roundness=3, detail=grain(8, 0.14))
    for x in (15.5, 24.5):
        c.line([(x, 8), (x, 34)], (78, 24, 42), 0.9, wood)
    for angle in range(0, 360, 45):
        c.dot(19.5 + 11.6 * math.cos(math.radians(angle + 22)), 20 + 11.6 * math.sin(math.radians(angle + 22)), GOLD[4])
    lay(back, c)
    turn = math.radians(133)  # The staff.
    along = lambda a, b: (32.5 + math.cos(turn) * a + math.sin(turn) * b, 33.5 - math.sin(turn) * a + math.cos(turn) * b)
    glow = along(28.5, 0)
    away = np.hypot(xs - glow[0], ys - glow[1])
    for radius, share in ((9, 0.25), (7, 0.4)):
        back[away < radius] = back[away < radius] * (1 - share) + np.array(rgb("#c070ff")) * share
    c = Canvas(SIZE, SIZE)
    c.part(limb([along(-4, 0), along(23, 0)], [3, 3.2]), LEATHER, roundness=0.9)
    c.part(limb([along(-4.6, 0), along(-2.6, 0)], [3.6, 3.6]), GOLD, roundness=0.8)
    for side in (-1, 1):
        c.part(limb([along(21, 0), along(24.5, side * 4.6), along(29, side * 4.8), along(31.5, side * 2.8)], [3, 2.6, 2.2, 1.4]), GOLD, roundness=0.8)
    c.part(oval(*glow, 3.9, 3.9), ramp("#3a1166", "#6f2bb0", "#a955ec", "#dba0ff", "#fff0ff"), roundness=1.4, base=0.5)
    c.dot(glow[0] - 2, glow[1] - 2, (255, 255, 255))
    c.dot(glow[0] - 1, glow[1] - 2, (255, 255, 255))
    lay(back, c)
    draw_sword(back, 47, (9.5, 31))
    return frame(back, ramp("#12302a", "#1f5a48", "#35896a", "#63c294", "#c8ffd8"), ramp("#2c0d4a", "#6a28a8", "#b060f0", "#f0c8ff"))


ICONS = {"MonsterKit": monster_kit, "CrowdKit": crowd_kit, "ActionKit": action_kit, "ClassKit": class_kit}

if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    for name in sys.argv[2:] or ICONS:
        icon = Image.fromarray(ICONS[name]().round().astype(np.uint8))
        icon.resize((80, 80), Image.NEAREST).save(os.path.join(sys.argv[1], f"icon_{name}.png"))
