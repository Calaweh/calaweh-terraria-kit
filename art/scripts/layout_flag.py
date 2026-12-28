"""Draws the flag that keeps the layout of a place: 4 pictures of waving cloth, 2 x 4 tiles each, and its item.

usage: layout_flag.py PLACEKIT_FOLDER
"""
import math
import os
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from goblin import BRASS, CLOTH, OUTLINE, WOOD
from shading import Canvas, limb, oval, polygon, ramp

STONE = ramp("#2f2f42", "#50536a", "#7a7f92", "#a9afb9", "#ced3d6")
GOLD = [(242, 198, 90), (255, 243, 180)]
FRAMES = 4


def flag(phase):
    canvas = Canvas(16, 32)
    canvas.part(limb([(3, 30), (3, 4)], [2.2, 1.8]), WOOD, roundness=0.7, edge=False, base=0.5)
    wave = lambda x: 1.1 * math.sin(phase + (x - 4) * 0.62) * min(1, (x - 3) / 5)
    top, bottom = [(x, 5 + wave(x)) for x in range(4, 15)], [(x, 16 + wave(x) + 0.05 * (x - 4)) for x in range(14, 3, -1)]
    cloth = canvas.part(polygon([*top, (12.4, 10.6 + wave(12)), *bottom]), CLOTH, roundness=1.4, contrast=0.8, base=0.5)
    for x in range(5, 14):  # Light runs along the folds.
        if math.cos(phase + (x - 4) * 0.62) > 0.75:
            canvas.line([(x, 6.4 + wave(x)), (x, 14.6 + wave(x))], CLOTH[4], 0.8, cloth)
    for y, row in enumerate(("..#..", ".###.", "#####", ".#.#.", ".###.")):  # A small house.
        for x, mark in enumerate(row):
            if mark == "#":
                canvas.dot(6 + x, 8 + y + wave(8), GOLD[y < 2], cloth)
    canvas.part(oval(3, 3, 1.7, 1.7), BRASS, roundness=0.8)
    canvas.part(oval(2.4, 29.6, 2.2, 1.6), STONE, roundness=0.9)
    canvas.part(oval(5.6, 30, 1.9, 1.4), STONE, roundness=0.8, base=0.42)
    return canvas.picture(OUTLINE).resize((32, 64), Image.NEAREST)


def cells(picture):
    """The game leaves two pixels between tiles."""
    sheet = Image.new("RGBA", (36, 72))
    for x in range(2):
        for y in range(4):
            sheet.paste(picture.crop((x * 16, y * 16, x * 16 + 16, y * 16 + 16)), (x * 18, y * 18))
    return sheet


if __name__ == "__main__":
    folder = os.path.join(sys.argv[1], "Layouts")
    os.makedirs(folder, exist_ok=True)
    pictures = [flag(i * math.tau / FRAMES) for i in range(FRAMES)]
    tiles = Image.new("RGBA", (36, 72 * FRAMES))
    for i, picture in enumerate(pictures):
        tiles.paste(cells(picture), (0, 72 * i))
    tiles.save(folder + "/LayoutFlagTile.png")
    small = pictures[0]
    small.crop(small.getbbox()).crop((0, 0, 32, 40)).save(folder + "/LayoutFlag.png")
