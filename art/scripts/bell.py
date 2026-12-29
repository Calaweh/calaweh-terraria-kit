"""Draws the alarm bell of a village: a brass bell in a wooden frame with a small roof. 2 x 3 tiles, and its item.

usage: bell.py PLACEKIT_FOLDER
"""
import os
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from goblin import OUTLINE
from shading import Canvas, oval, polygon, ramp

WOOD = ramp("#2e1b12", "#4f2f1c", "#77492a", "#a06a3c", "#c48d55")
ROOF = ramp("#3a1418", "#621f22", "#8f302b", "#bb4a36", "#d9714a")
BRASS = ramp("#4a2c0c", "#7e5212", "#b8831f", "#e6b83c", "#fdeb8f")
WIDE, HIGH = 2, 3


def bell():
    canvas = Canvas(16, 24)
    for left in (1.4, 12.4):  # Two posts on their feet.
        canvas.part(polygon([(left, 6), (left + 2.2, 6), (left + 2.2, 23.6), (left, 23.6)]), WOOD, roundness=0.8, base=0.5)
    canvas.part(polygon([(0.4, 22), (4.6, 22), (4.6, 23.8), (0.4, 23.8)]), WOOD, roundness=0.6, base=0.42)
    canvas.part(polygon([(11.4, 22), (15.6, 22), (15.6, 23.8), (11.4, 23.8)]), WOOD, roundness=0.6, base=0.42)
    canvas.part(polygon([(2.6, 6.2), (13.4, 6.2), (13.4, 8.2), (2.6, 8.2)]), WOOD, roundness=0.7, base=0.55)  # The beam.
    canvas.part(polygon([(8, 0.3), (15.8, 5.4), (15.2, 6.8), (0.8, 6.8), (0.2, 5.4)]), ROOF, roundness=1.4, base=0.52)
    canvas.line([(8, 8), (8, 9.6)], BRASS[1], 1.0)
    canvas.part(polygon([(6.4, 9.4), (9.6, 9.4), (11, 12.4), (11.4, 15.6), (12.2, 17.4), (3.8, 17.4), (4.6, 15.6), (5, 12.4)]), BRASS, roundness=2.0, contrast=1.1, base=0.55)
    canvas.line([(4.4, 16.2), (11.6, 16.2)], BRASS[1], 0.8)
    canvas.dot(6, 11, BRASS[4])
    canvas.dot(6, 12, BRASS[4])
    canvas.part(oval(8, 18.6, 1.2, 1.2), BRASS, roundness=0.8, base=0.4)  # The clapper.
    canvas.line([(9, 19), (10.6, 21.4)], WOOD[3], 0.7)  # Its rope.
    return canvas.picture(OUTLINE).resize((WIDE * 16, HIGH * 16), Image.NEAREST)


if __name__ == "__main__":
    folder = os.path.join(sys.argv[1], "Bells")
    os.makedirs(folder, exist_ok=True)
    picture = bell()
    sheet = Image.new("RGBA", (WIDE * 18, HIGH * 18))
    for x in range(WIDE):
        for y in range(HIGH):  # The game leaves two pixels between tiles.
            sheet.paste(picture.crop((x * 16, y * 16, x * 16 + 16, y * 16 + 16)), (x * 18, y * 18))
    sheet.save(folder + "/BellTile.png")
    small = picture.resize((24, 36), Image.NEAREST)
    small.crop(small.getbbox()).save(folder + "/AlarmBell.png")
    if len(sys.argv) > 2:
        picture.resize((WIDE * 128, HIGH * 128), Image.NEAREST).save(sys.argv[2])
