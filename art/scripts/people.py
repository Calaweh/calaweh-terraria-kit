"""Draws the pictures of PlaceKit. usage: people.py mods/PlaceKit"""
import os
import sys

from PIL import Image

SCALE = 2
MARK = """
.kk.....kk.
krrk...krrk
.kwrk.krwk.
..kwrkrwk..
...kwrwk...
...krwrk...
..krwkwrk..
kkrwk.kwrkk
kbbk...kbbk
kbkk...kkbk
.kk.....kk.
"""
COLOURS = {"k": (30, 8, 16), "r": (226, 52, 60), "w": (255, 178, 150), "b": (134, 78, 44)}


def drawn(rows):
    rows = rows.strip("\n").split("\n")
    picture = Image.new("RGBA", (len(rows[0]), len(rows)))
    for y, row in enumerate(rows):
        for x, mark in enumerate(row):
            if mark in COLOURS:
                picture.putpixel((x, y), (*COLOURS[mark], 255))
    return picture.resize((picture.width * SCALE, picture.height * SCALE), Image.NEAREST)


def export(mod):
    os.makedirs(mod + "/Art", exist_ok=True)
    drawn(MARK).save(mod + "/Art/WarMark.png", optimize=True)


if __name__ == "__main__":
    export(sys.argv[1])
