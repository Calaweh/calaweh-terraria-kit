"""Draws the altar of a village: a crystal that floats over a bowl of old stone. 4 pictures, 3 x 4 tiles each, and its item.

usage: altar.py PLACEKIT_FOLDER
"""
import math
import os
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from goblin import OUTLINE
from shading import Canvas, oval, polygon, ramp

STONE = ramp("#2b2c3d", "#474a60", "#6d7288", "#979eb0", "#c3cad2")
DARK = ramp("#23243a", "#383b52", "#565a72", "#7a8095", "#9ba2b2")
MOSS = ramp("#1f3a2a", "#2f5c3a", "#4a8748", "#79b45c", "#a9d67c")
CRYSTAL = ramp("#0f4a4c", "#1c7f6e", "#3cc08a", "#8ff0b4", "#e6ffe2")
GLOW = (143, 240, 180)
FRAMES, WIDE, HIGH = 4, 3, 4


def altar(phase):
    canvas = Canvas(24, 32)
    canvas.part(polygon([(2, 28), (22, 28), (23, 31.6), (1, 31.6)]), DARK, roundness=1.0, base=0.5)
    canvas.part(polygon([(4, 25), (20, 25), (21, 28.4), (3, 28.4)]), STONE, roundness=1.0, base=0.52)
    canvas.part(polygon([(8.4, 19), (15.6, 19), (16.6, 25.4), (7.4, 25.4)]), DARK, roundness=1.5, base=0.5)
    canvas.part(polygon([(4, 16.2), (20, 16.2), (17, 20.2), (7, 20.2)]), STONE, roundness=1.3, base=0.54)
    for left in (2.6, 18.4):  # Two horns hold the light.
        inner = 1.6 if left < 12 else -1.6
        canvas.part(polygon([(left, 17.6), (left + 3, 17.6), (left + 1.5 + inner * 0.2, 9 + abs(inner))]), STONE, roundness=0.9, base=0.5)
    for y, light in ((21.5, 3), (23.5, 3)):  # A sign on the foot.
        canvas.line([(11, y), (13, y)], CRYSTAL[2 + (math.sin(phase) > 0)], 0.8)
    canvas.dot(12, 22, CRYSTAL[light])
    for x, y, size in ((3.4, 28.2, 1.7), (6.2, 28.6, 1.1), (18.8, 25.2, 1.4), (6.6, 16.6, 1.1)):
        canvas.part(oval(x, y, size, size * 0.6), MOSS, roundness=0.7, edge=False, base=0.6)
    lift = round(1.1 * math.sin(phase))
    middle = 8 + lift
    canvas.part(polygon([(12, middle - 7), (15.8, middle - 1), (12, middle + 6), (8.2, middle - 1)]), CRYSTAL, roundness=1.6, contrast=1.1, base=0.55)
    canvas.line([(12, middle - 5), (12, middle + 4)], CRYSTAL[3], 0.8)
    canvas.line([(9.6, middle - 1), (14.4, middle - 1)], CRYSTAL[1], 0.8)
    canvas.dot(10, middle - 3, CRYSTAL[4])
    canvas.dot(11, middle - 4, CRYSTAL[4])
    for i in range(3):  # Sparks rise around it.
        rise = (phase / math.tau + i / 3) % 1
        canvas.dot(12 + (6, -6, 5)[i] - (2, -2, 1)[i] * rise, 15 - 10 * rise, GLOW)
    return canvas.picture(OUTLINE).resize((WIDE * 16, HIGH * 16), Image.NEAREST)


if __name__ == "__main__":
    folder = os.path.join(sys.argv[1], "Hearts")
    os.makedirs(folder, exist_ok=True)
    pictures = [altar(i * math.tau / FRAMES) for i in range(FRAMES)]
    sheet = Image.new("RGBA", (WIDE * 18, HIGH * 18 * FRAMES))
    for i, picture in enumerate(pictures):
        for x in range(WIDE):
            for y in range(HIGH):  # The game leaves two pixels between tiles.
                sheet.paste(picture.crop((x * 16, y * 16, x * 16 + 16, y * 16 + 16)), (x * 18, (i * HIGH + y) * 18))
    sheet.save(folder + "/RevivalAltarTile.png")
    small = pictures[0].resize((24, 32), Image.NEAREST).resize((24, 32))
    small.crop(small.getbbox()).save(folder + "/RevivalAltar.png")
