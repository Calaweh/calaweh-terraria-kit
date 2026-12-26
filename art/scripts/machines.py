"""The gears, the chain and the elevator of the sunken temple. Every step of a rotation is drawn anew, so light always comes from above.

usage: machines.py WORLDTRAVEL_FOLDER [PREVIEW.png]
"""
import math
import os
import sys

import numpy as np
from PIL import Image

from shading import Canvas, limb, oval, polygon, ramp
from temple import BRONZE, CORAL, GLOW, MOSS, OUTLINE, PEARL, STONE, light_up

PATINA = ramp("#1d2f33", "#2f5552", "#4a8073", "#7cb39a", "#c4e6c4")
GOLD = ramp("#33262a", "#6b4a35", "#a67a3f", "#dcb45a", "#fff0ae")
TEETH = 8  # For each tile of radius. Must be the same in GearTrain.cs.
FRAMES = {1: (36, 4), 2: (36, 4), 3: (24, 6)}  # Size: pictures, and how often the gear looks the same in one turn. As in Gears.cs.
NAMES = {1: "GearSmall", 2: "GearMedium", 3: "GearLarge"}


def gear(size, angle):
    radius, teeth = size * 8, size * TEETH
    side = 2 * (radius + 4)
    c = side / 2
    canvas = Canvas(side, side)
    at = lambda a, r: (c + math.cos(a) * r, c + math.sin(a) * r)

    # The body with its teeth: flat tips, slanted sides.
    points = []
    for i in range(teeth):
        a, step = angle + math.tau * i / teeth, math.tau / teeth
        points += [at(a - step * 0.33, radius - 1.6), at(a - step * 0.17, radius + 1.7), at(a + step * 0.17, radius + 1.7), at(a + step * 0.33, radius - 1.6)]
    metal = PATINA if size == 2 else GOLD if size == 1 else BRONZE
    canvas.part(polygon(points), metal, roundness=1.3, contrast=1.3, base=0.58 if size == 1 else 0.46)
    if size == 1:
        canvas.part(oval(c, c, 4.6, 4.6), metal, roundness=1, base=0.3)
        for i in range(4):
            canvas.dot(*(v - 0.5 for v in at(angle + math.tau * i / 4, 4.4)), metal[0])
        return canvas.picture(OUTLINE)

    # Inside the rim it is open, except for the spokes.
    rim, hub, spokes = radius - (4.4 if size == 2 else 5.6), 4.4 if size == 2 else 7, FRAMES[size][1]
    hole = np.array(canvas.mask(oval(c, c, rim, rim)).resize((side, side), Image.BOX)) > 127
    canvas.pixels[hole] = 0
    for i in range(spokes):
        a = angle + math.tau * (i + 0.5) / spokes
        canvas.part(limb([at(a, hub - 1), at(a, rim + 1)], [3.4 if size == 2 else 4.4, 2.6 if size == 2 else 3.4]), metal, roundness=0.9, base=0.5)
    ys, xs = np.mgrid[0:side, 0:side] + 0.5
    distance, solid = np.hypot(xs - c, ys - c), canvas.pixels[..., 3] > 0
    groove = solid & (abs(distance - radius + 2.6) < 0.55)
    canvas.pixels[groove, :3] = metal[1]
    if size == 3:  # Old metal turns green in places. The places turn with the gear, and repeat with its spokes.
        around = np.arctan2(ys - c, xs - c) - angle
        green = solid & (np.sin(around * spokes + distance * 0.55) + 0.5 * np.sin(around * spokes * 2 - distance * 0.9) > 0.95)
        tone = np.clip((canvas.pixels[..., :3].mean(-1) / 48).astype(int), 0, 4)
        canvas.pixels[green, :3] = PATINA[tone][green]
        for i in range(12):  # Rivets on the rim.
            canvas.dot(*(v - 0.5 for v in at(angle + math.tau * (i + 0.5) / 12, rim + 2.4)), metal[4])
    canvas.part(oval(c, c, hub, hub), metal, roundness=1.2, contrast=1.2, base=0.5)
    return canvas.picture(OUTLINE)


def hub(kind):
    """0: the pin of an axle, 1: a dark pearl, 2: a glowing pearl."""
    canvas = Canvas(18, 18)
    if kind == 0:
        canvas.part(oval(9, 9, 3, 3), STONE, roundness=1, base=0.6)
        canvas.part(oval(9, 9, 1.4, 1.4), GOLD, roundness=0.6, base=0.8, edge=False)
        return canvas.picture(OUTLINE)
    canvas.part(oval(9, 9, 5.6, 5.6), GOLD, roundness=1, base=0.5)
    for i in range(6):
        canvas.dot(8.5 + math.cos(math.tau * i / 6) * 4.6, 8.5 + math.sin(math.tau * i / 6) * 4.6, GOLD[4])
    canvas.part(oval(9, 9, 3.4, 3.4), PEARL if kind == 2 else STONE, roundness=1.4, contrast=1.2, edge=kind == 1, base=0.62)
    canvas.dot(7.6, 7.4, GLOW[2] if kind == 2 else STONE[5])
    return canvas.picture(OUTLINE)


def chain():
    """One link from the front and one from the side, six pixels high, so that it repeats."""
    canvas = Canvas(5, 6)
    for x, y, shade in ((1, 0, 3), (3, 0, 1), (1, 1, 3), (3, 1, 1), (1, 2, 2), (2, 2, 4), (3, 2, 1), (2, 3, 3), (2, 4, 2), (2, 5, 4), (1, 5, 3), (3, 5, 1)):
        canvas.dot(x, y, BRONZE[shade])
    for y in range(6):
        for x in (0, 4) if y in (5, 0, 1, 2) else (1, 3):
            canvas.dot(x, y, OUTLINE)
    canvas.dot(2, 0, OUTLINE)
    canvas.dot(2, 1, OUTLINE)
    return Image.fromarray(canvas.pixels.astype(np.uint8))


def elevator(lit):
    """The surface is 14 pixels below the upper edge. Lamps and rings for the chains stand on it."""
    canvas = Canvas(44, 30)
    ys, xs = np.mgrid[0:30, 0:44]
    grain = 0.07 * np.sin(xs * 2.1 + ys * 1.7) + 0.05 * np.sin(xs * 0.9 - ys * 2.6)
    # Below: a carved shell that carries the slab.
    for i in range(7):
        a, b = math.pi * i / 7, math.pi * (i + 1) / 7
        at = lambda t, r: (22 - math.cos(t) * 12 * r, 19 + math.sin(t) * 9 * r)
        canvas.part(polygon([(22, 19), at(a, 1), at((a + b) / 2, 1.1), at(b, 1)]), STONE, roundness=1, detail=grain, base=0.42)
    canvas.part(polygon([(3, 18), (41, 18), (38, 22), (6, 22)]), STONE, roundness=1, detail=grain, base=0.36)
    # The slab with a metal edge.
    canvas.part(polygon([(2, 14), (42, 14), (42, 19), (2, 19)]), STONE, roundness=1.1, detail=grain, base=0.62)
    for x in (12, 32):
        canvas.line([(x, 15), (x, 18)], STONE[1], 0.8)
    canvas.line([(2, 14.5), (42, 14.5)], GOLD[3], 1)
    for x in range(4, 42, 6):
        canvas.dot(x, 14, GOLD[4])
    canvas.part(oval(22, 18.6, 3, 2.8), GOLD, roundness=0.9, base=0.6)
    canvas.part(oval(22, 18.6, 1.7, 1.7), PEARL if lit else STONE, roundness=0.8, edge=False, base=0.7)
    for x in (4, 40):  # Lamps on short posts.
        canvas.line([(x - 0.5, 8), (x - 0.5, 14)], GOLD[3], 1)
        canvas.line([(x + 0.5, 8), (x + 0.5, 14)], GOLD[1], 1)
        if lit:
            light_up(canvas, x, 7, 11, (150, 246, 240), 0.55)
        canvas.part(oval(x, 5.4, 2.8, 2.8), PEARL if lit else STONE, roundness=1.3, contrast=1.2, edge=not lit, base=0.62)
        canvas.dot(x - 1.2, 4, GLOW[2] if lit else STONE[5])
        canvas.line([(x - 2.4, 2.4), (x + 2.4, 2.4)], GOLD[3], 1)
    for x in (9, 35):  # Rings that hold the chains.
        canvas.part(oval(x, 12.4, 2, 2), GOLD, roundness=0.7, base=0.6)
        canvas.dot(x - 0.5, 12, OUTLINE)
    for x, length in ((7, 4), (16, 3), (27, 5), (37, 3)):  # Weed that came along from the water.
        for i in range(length):
            canvas.dot(x, 19 + i, MOSS[2 if i == 0 else 1 if i < length - 1 else 0])
    canvas.dot(30, 21, CORAL[3])
    canvas.dot(31, 20, CORAL[2])
    return canvas.picture(OUTLINE)


def stack(pictures, sideways=False):
    width, height = pictures[0].size
    sheet = Image.new("RGBA", (width * len(pictures), height) if sideways else (width, height * len(pictures)))
    for i, picture in enumerate(pictures):
        sheet.paste(picture, (i * width, 0) if sideways else (0, i * height))
    return sheet


def sheets():
    result = {NAMES[size]: stack([gear(size, math.tau * i / (count * repeats)) for i in range(count)]) for size, (count, repeats) in FRAMES.items()}
    return {**result, "GearHubs": stack([hub(i) for i in range(3)], True), "Chain": chain(), "Elevator": stack([elevator(False), elevator(True)])}


def drive(size, angle, direction, other):
    """The same calculation as in GearTrain.cs, to see in the preview whether teeth and gaps meet."""
    return direction + math.pi - math.pi / (other * TEETH) + size / other * (direction - angle)


def preview(path):
    """The machine as it is built in SunkenTemple.cs, at two moments."""
    tile, scale = 8, 5
    views = []
    for time in (0, 40):
        view = Image.new("RGBA", (27 * tile, 15 * tile), (30, 46, 66, 255))
        row = [((21, 6), 3), ((17, 9), 2), ((14, 5), 3), ((10, 5), 1), ((7, 5), 2)]
        angle = time * 0.012
        for i, (place, size) in enumerate(row):
            if i:
                (x, y), before = row[i - 1]
                angle = drive(before, angle, math.atan2(place[1] - y, place[0] - x), size)
            count, repeats = FRAMES[size]
            step = math.tau / count / repeats
            center = [v * tile + tile // 2 for v in place]
            if i == 4:
                link = chain()
                for y in range(center[1] - 6, -6, -6):
                    view.alpha_composite(link, (center[0] - 2, max(0, y)), (0, max(0, -y)))
            for picture in (gear(size, round(angle / step) * step), hub(2 if i in (0, 4) else 0)):
                view.alpha_composite(picture, tuple(v - picture.width // 2 for v in center))
        lift = elevator(time > 0)
        view.alpha_composite(lift, (0, 60))
        views.append(view)
    stack(views).resize((27 * tile * scale, 30 * tile * scale), Image.NEAREST).save(path)


if __name__ == "__main__":
    folder = sys.argv[1] + "/Machines/Art"
    os.makedirs(folder, exist_ok=True)
    for name, picture in sheets().items():
        picture.resize((picture.width * 2, picture.height * 2), Image.NEAREST).save(f"{folder}/{name}.png", optimize=True)
        print(name, picture.size)
    if len(sys.argv) > 2:
        preview(sys.argv[2])
