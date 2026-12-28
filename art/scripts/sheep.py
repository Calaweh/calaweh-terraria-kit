"""Draws the sheep of the villages: standing, four steps of walking, and two pictures of grazing. It looks to the left.

usage: sheep.py mods/WorldTravel [PREVIEW.png]
"""
import math
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from shading import Canvas, limb, oval, ramp

WIDTH, HEIGHT = 26, 18
WOOL = ramp("#665a80", "#9488ad", "#beb1c4", "#dfd3cd", "#f3ead8", "#fffcf0")  # Violet shadows, warm light, as on the island.
FACE = ramp("#2a1f33", "#43323f", "#604850", "#836560", "#a98a78")
FAR = ramp("#241b2e", "#33283a", "#443540", "#54424a")
INK = (38, 28, 48)
CURLS = ((9.6, 8, 2.9), (12.8, 6, 3), (16.6, 5.8, 3), (20, 7.6, 2.8), (20.2, 10.4, 2.6), (16.8, 11.4, 2.8), (12.8, 11.6, 2.8), (9.2, 10.6, 2.5), (14.6, 8.8, 3.2))


def draw(step=None, graze=None):
    """`step` 0 to 3 while walking. `graze` 0 or 1 with the head in the grass."""
    canvas = Canvas(WIDTH, HEIGHT)
    lift = 0 if step is None else (0, -0.6, 0, -0.6)[step]
    ground = 16.4

    def leg(x, phase, far):
        swing, up = (0, 0) if step is None else (2.1 * math.cos((step + phase) * math.pi / 2), max(0, 1.5 * math.sin((step + phase) * math.pi / 2)))
        foot = x + swing, ground - up
        canvas.part(limb([(x, 11), (x + swing * 0.4 + 0.2, 13.8 - up / 2), foot], [2.4, 1.7, 1.7]), FAR if far else FACE, roundness=0.8, base=0.4 if far else 0.55)

    leg(10.6, 2, True)
    leg(19.6, 0, True)
    leg(8.9, 0, False)
    leg(17.9, 2, False)

    def curls(d):
        for x, y, r in CURLS:
            oval(x, y + lift, r, r)(d)

    ys, xs = np.mgrid[0:HEIGHT, 0:WIDTH] + 0.5
    detail = np.zeros((HEIGHT, WIDTH))
    for x, y, r in CURLS:  # Every curl has its own light.
        right, down = xs - x, ys - y - lift
        inside = np.hypot(right, down) < r
        light = -(right * 0.55 + down * 0.83) / r
        detail[inside] = (light * 0.2)[inside]
    detail -= np.clip((ys - 9 - lift) * 0.055, 0, 0.3)
    canvas.part(oval(23, 8 + lift, 1.5, 1.3), WOOL, roundness=0.8, base=0.5)  # Tail.
    body = canvas.part(curls, WOOL, roundness=2.4, contrast=0.7, detail=detail, base=0.68)
    for x, y in ((11.5, 8.4), (15.2, 7), (19, 8.6), (13.6, 11.4), (17.6, 11.6), (20.8, 11.4)):  # Edges of single curls.
        y += lift
        canvas.line([(x - 1.6, y + 0.9), (x - 0.4, y + 1.2), (x + 0.7, y + 0.5), (x + 1, y - 0.8)], WOOL[2] if y < 10 else WOOL[1], within=body)

    x, y = (5.6, 7.4 + lift) if graze is None else (4.8, 12.2 + graze * 0.8)
    slope = 0.5 if graze is None else 1.1
    nose = x - 2.6 * math.cos(slope), y + 2.6 * math.sin(slope)
    if graze is not None:
        canvas.part(limb([(8.4, 9), (x + 0.8, y - 1)], [5, 3.8]), WOOL, roundness=1.2, base=0.55)
    canvas.part(limb([(x + 0.6, y - 0.4), nose], [4.6, 3]), FACE, roundness=1.1, base=0.55)
    canvas.part(limb([(x + 1.6, y - 1), (x + 4.4, y + 0.2)], [2, 1.4]), FACE, roundness=0.7, base=0.62)  # Ear.
    canvas.part(oval(x + 0.9, y - 2.5, 2.2, 1.4), WOOL, roundness=0.9, base=0.7)  # Tuft.
    canvas.dot(x - 0.9, y - 0.6, (250, 240, 214))
    canvas.dot(x - 1.9, y - 0.6, (24, 16, 30))
    return canvas.picture(INK)


def main():
    frames = [draw(), *(draw(step=i) for i in range(4)), draw(graze=0), draw(graze=1)]
    sheet = Image.new("RGBA", (WIDTH, HEIGHT * len(frames)))
    for i, frame in enumerate(frames):
        sheet.paste(frame, (0, i * HEIGHT))
    sheet.resize((WIDTH * 2, sheet.height * 2), Image.NEAREST).save(os.path.join(sys.argv[1], "Villages/Sheep.png"), optimize=True)
    if len(sys.argv) > 2:
        preview = Image.new("RGBA", (WIDTH * 4 * 8, HEIGHT * 2 * 8), (120, 168, 150, 255))
        for i, frame in enumerate(frames):
            large = frame.resize((WIDTH * 8, HEIGHT * 8), Image.NEAREST)
            preview.alpha_composite(large, (i % 4 * WIDTH * 8, i // 4 * HEIGHT * 8))
        preview.save(sys.argv[2])


if __name__ == "__main__":
    main()
