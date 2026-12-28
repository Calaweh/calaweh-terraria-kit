"""Puts the finished pictures of art/sprites into the mod. They are drawn by hand, one dot for each two pixels of the game.

usage: sprites_export.py WORLDTRAVEL_FOLDER
"""
import os
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from export import decoration_sheet, save

SPRITES = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sprites")
HANGING = "Bell", "MineLamp", "Stalactite"
# Blocks: width and height, as in VillageThings.cs.
SIZES = {"Bell": (3, 3), "Cart": (4, 3), "ClockFace": (5, 5), "Hive": (2, 3), "Well": (5, 5), "MayorDesk": (5, 4), "Stove": (4, 4), "TaxDesk": (4, 3),
         "Bar": (5, 3), "Forge": (5, 4), "MineLamp": (2, 3), "Shelf": (4, 4), "Signpost": (2, 4), "ToolBoard": (3, 3), "Stalactite": (2, 4)}


def pictures(name):
    paths = [f"{SPRITES}/villages/{name}_{n}.png" for n in range(1, 7)] if name == "Stalactite" else [f"{SPRITES}/villages/{name}.png"]
    return [Image.open(path).convert("RGBA") for path in paths]


def main():
    for name, (width, height) in SIZES.items():
        save(decoration_sheet(width, height, name in HANGING, pictures(name)), f"{sys.argv[1]}/Villages/Art/Village{name}.png")


if __name__ == "__main__":
    main()
