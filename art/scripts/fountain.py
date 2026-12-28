"""The fountain on the market square: a carved basin, a bowl on a column, and water that runs. Four pictures of 72 x 48.

usage: fountain.py PREVIEW.png     village_export.py puts it into the mod
"""
import math
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from goblin import BRASS
from shading import Canvas, limb, oval, polygon, ramp

STONE = ramp("#34323f", "#5e5f70", "#8d8f9b", "#bdbbb8", "#e8e0d0", "#fffaf0")
WATER = ramp("#14406e", "#1f69a4", "#2f97cf", "#66cbec", "#c4f4ff")
FRAMES, WIDTH, HEIGHT, MIDDLE = 4, 72, 48, 36


def stream(canvas, start, end, phase, width):
    """Water in a curve. Light spots run down with every picture; after the last one they are where they began."""
    (x0, y0), (x1, y1) = start, end
    steps = int(abs(y1 - y0) * 2)
    for i in range(steps + 1):
        t = i / steps
        x, y = x0 + (x1 - x0) * math.sqrt(t), y0 + (y1 - y0) * t
        for w in range(width):
            run = (y - phase * 2 + w * 3) % 8
            canvas.dot(x + w - width / 2, y, WATER[4] if run < 2 else WATER[3] if run < 5 or w == 0 else WATER[2])


def jet(canvas, side, reach, top, phase):
    """Up from the tip and down into the upper bowl."""
    for i in range(25):
        t = i / 24
        x, y = MIDDLE + side * reach * t, 8 - (8 - top) * 4 * t * (1 - t) + 6 * t * t
        canvas.dot(x, y, WATER[4] if (i - phase * 2) % 8 < 3 else WATER[3])


def fountain(number):
    phase = number
    c = Canvas(WIDTH, HEIGHT)
    grain = (np.random.default_rng(5).random((HEIGHT, WIDTH)) - 0.5) * 0.16
    # The water in the basin, seen a little from above.
    c.part(oval(MIDDLE, 34, 29, 3.4), WATER[:4], roundness=1, base=0.5)
    for i in range(9):
        x = 11 + i * 6 + (phase * 2 + i) % 5
        c.line([(x, 32.5 + i % 2), (x + 2.4, 32.5 + i % 2)], WATER[3 + i % 2], 0.9)
    # Column and upper bowl.
    c.part(limb([(MIDDLE, 34), (MIDDLE, 31), (MIDDLE, 27), (MIDDLE, 23), (MIDDLE, 19)], [12, 8, 9, 5, 7]), STONE, roundness=1.6, detail=grain)
    c.line([(MIDDLE - 4, 31), (MIDDLE + 4, 31)], STONE[1], 0.9)
    c.part(polygon([(19, 14), (53, 14), (48, 18), (41, 21), (31, 21), (24, 18)]), STONE, roundness=1.8, base=0.5, detail=grain)
    c.part(limb([(MIDDLE, 14), (MIDDLE, 9.5)], [6, 3.4]), STONE, roundness=1)
    c.part(oval(MIDDLE, 8.4, 2, 2), BRASS, roundness=0.8)
    c.line([(21, 13), (51, 13)], WATER[3], 1.4)
    c.part(limb([(19, 14.4), (53, 14.4)], [2.6, 2.6]), STONE, roundness=0.8, base=0.72)
    # The basin: a rim, panels with a carved arch, a step.
    c.part(polygon([(6, 36), (66, 36), (64, 45), (8, 45)]), STONE, roundness=1.8, base=0.46, detail=grain)
    for i in range(5):
        x = 14.5 + i * 10.8
        c.part(polygon([(x - 3.6, 44), (x - 3.6, 40.4), (x - 2, 38.8), (x + 2, 38.8), (x + 3.6, 40.4), (x + 3.6, 44)]), STONE[:4], roundness=0.8, edge=False, base=0.12)
        c.line([(x - 3.4, 44), (x + 3.6, 44)], STONE[4], 0.9)
        c.dot(x - 0.5, 41.4, BRASS[3])
        c.dot(x + 0.5, 41.4, BRASS[2])
    c.part(limb([(5, 36.6), (67, 36.6)], [3.4, 3.4]), STONE, roundness=0.9, base=0.74)
    for x in range(12, 66, 9):
        c.line([(x, 35.6), (x, 38)], STONE[2], 0.8)
    c.part(polygon([(3, 45), (69, 45), (70, 48), (2, 48)]), STONE[1:5], roundness=0.6, base=0.5)
    # Running water in front of it.
    for side in (-1, 1):
        for start, end, width in ((17, 23, 3), (12.5, 16, 2), (7, 8.5, 2)):
            stream(c, (MIDDLE + side * start, 14.5 if start == 17 else 15.5), (MIDDLE + side * end, 34), phase + start, width)
            x = MIDDLE + side * end
            for i in range(3):
                c.dot(x - 2 + (phase + i * 2) % 5, 33 - (phase + i) % 3, WATER[4])
        jet(c, side, 7, 2, phase)
        jet(c, side, 12, 4.4, phase + 1)
    return c.picture((30, 34, 52))


if __name__ == "__main__":
    pictures = [fountain(i) for i in range(FRAMES)]
    sheet = Image.new("RGBA", (WIDTH * FRAMES, HEIGHT), (120, 170, 220, 255))
    for i, picture in enumerate(pictures):
        sheet.alpha_composite(picture, (i * WIDTH, 0))
    sheet.resize((sheet.width * 5, sheet.height * 5), Image.NEAREST).save(sys.argv[1])
