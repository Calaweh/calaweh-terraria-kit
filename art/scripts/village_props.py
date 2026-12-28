"""Draws five village props in the style of the game: TradeCart, NoticeBoard, StoreSign, Trestle, ToolRack.

Version 2: the level of detail follows vanilla and Calamity furniture. Their pictures are also made of 2 x 2 groups,
but almost every group carries something: a plank joint, an inner frame, a nail, a fold.
So the parts here are bevelled boxes (light top and left, dark bottom and right) with joints, insets and small
bright spots, and only round things (the sack) use a blurred, round shading.

Everything is drawn at half size (one picture pixel = two game pixels) and then doubled with nearest neighbour.
Light comes from the upper left. Each part has an edge in the darkest colour of its own family; where a part meets
the background without such an edge, a dark outline is added. Only Pillow is used.

Drawn by Claude Duet. village_export.py puts the pictures into the mod.

usage: village_props.py OUTPUT_FOLDER
Writes TradeCart.png, NoticeBoard.png, StoreSign.png, Trestle.png, ToolRack.png,
preview_x4.png (all five, four times the game size) and size_check.png / size_check_x3.png
(game size, on a tile grid, next to a player-sized figure).
"""
import math
import os
import sys

import village as v
from materials import rgb
import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def hexes(*colors):
    return [tuple(int(c[i:i + 2], 16) for i in (1, 3, 5)) for c in colors]


# Colour families, darkest (the edge) to brightest. Shadows lean blue or purple, light leans yellow.
WOOD = hexes("#4a2f2a", "#6e4630", "#96643c", "#c08a50", "#e0b070")
PALE = hexes("#553632", "#8a6044", "#b8884c", "#dcb070", "#f4d898")
DARK = hexes("#33201f", "#55352b", "#784c34", "#9c6a40", "#c08a50")  # Chest on the sign, rail on the wall.
FAR = hexes("#2a1d2a", "#43303a", "#5c4040", "#74543e")  # Parts further away: darker, fewer colours.
CANVAS = hexes("#5a4650", "#8c7468", "#b8a084", "#dcc8a0", "#f4e8c4")
RED = hexes("#3e1428", "#6e1c30", "#a82c34", "#d84c3c", "#f88c58")
IRON = hexes("#1e2236", "#343a54", "#565f78", "#8692a4", "#c4d0d4", "#eef4ec")
BRASS = hexes("#4f2c16", "#8c5420", "#c98b30", "#f2c65a", "#fff3b4")
PAPER = hexes("#5a5268", "#9890a0", "#cac2b8", "#ece4cc", "#fffaea")
NOTE = hexes("#5e4a3a", "#a08458", "#d4b874", "#f0dc98", "#fff4c8")
SACK = hexes("#46323e", "#6e5048", "#9a7656", "#c49e6a", "#e4c88c")
OUTLINE = hexes("#1c1424")[0]
EDGES = {ramp[0] for ramp in (WOOD, PALE, DARK, FAR, CANVAS, RED, IRON, BRASS, PAPER, NOTE, SACK)} | {OUTLINE}


def letters(ramp):
    """a = the edge colour, b, c, ... brighter."""
    return {chr(ord("a") + i): c for i, c in enumerate(ramp)}


class Drawing:
    def __init__(self, width, height):
        self.w, self.h = width, height
        self.px = {}

    def set(self, x, y, color):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.px[(x, y)] = color

    def box(self, x0, y0, x1, y1, r, edge=True, joints_y=(), joints_x=(), nails=(), nail=None):
        """A bevelled block: edge, a bright top row and left column, a dark bottom row and right column.
        `joints_y` and `joints_x` are plank joints: a dark line with a bright line under it or right of it."""
        ix0, iy0, ix1, iy1 = (x0 + 1, y0 + 1, x1 - 1, y1 - 1) if edge else (x0, y0, x1, y1)
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                if edge and (x in (x0, x1) or y in (y0, y1)):
                    c = r[0]
                else:
                    c = r[2]
                    if y == iy1 or x == ix1:
                        c = r[1]
                    if x == ix0 and y != iy1:
                        c = r[3]
                    if y == iy0 and x != ix1:
                        c = r[4] if len(r) > 4 else r[3]
                    if iy0 < y < iy1:
                        if y in joints_y:
                            c = r[1]
                        elif y - 1 in joints_y and x not in (ix0, ix1):
                            c = r[3]
                        if x in joints_x:
                            c = r[1]
                        elif x - 1 in joints_x and x != ix1 and y not in joints_y:
                            c = r[3]
                self.set(x, y, c)
        for x, y in nails:
            self.set(x, y, nail or IRON[3])

    def rod(self, a, b, r, light=3, dark=1):
        """A thin pole: one bright line and one dark line next to it, on the side away from the light."""
        (x0, y0), (x1, y1) = a, b
        steep = abs(y1 - y0) >= abs(x1 - x0)
        n = max(abs(x1 - x0), abs(y1 - y0))
        for i in range(n + 1):
            t = i / n if n else 0
            x, y = round(x0 + (x1 - x0) * t), round(y0 + (y1 - y0) * t)
            self.set(x, y, r[light])
            if steep:
                self.set(x + 1, y, r[dark])
            else:
                self.set(x, y + 1, r[dark])

    def paint(self, x0, y0, rows, colors):
        """Hand-placed pixels. '.' leaves what is there."""
        for dy, row in enumerate(rows):
            for dx, ch in enumerate(row):
                if ch != ".":
                    self.set(x0 + dx, y0 + dy, colors[ch])

    def round_part(self, shape, r, base=0.5, roundness=1.3):
        """For round things: shading from a blurred copy of the shape, edge in the darkest colour on the shadow side."""
        mask = Image.new("L", (self.w, self.h), 0)
        shape(ImageDraw.Draw(mask))
        inside = {(x, y) for y in range(self.h) for x in range(self.w) if mask.getpixel((x, y)) > 127}
        soft = mask.resize((self.w * 4, self.h * 4), Image.NEAREST).filter(ImageFilter.GaussianBlur(roundness * 4)).resize((self.w, self.h), Image.BOX)

        def s(x, y):
            return soft.getpixel((x, y)) / 255 if 0 <= x < self.w and 0 <= y < self.h else 0.0

        top = len(r) - 1
        for x, y in inside:
            gx, gy = s(x + 1, y) - s(x - 1, y), s(x, y + 1) - s(x, y - 1)
            bright = base + 1.4 * (0.55 * gx + 0.83 * gy)
            index = min(max(round(bright * (top - 1)), 0), top - 1) + 1
            if any((x + dx, y + dy) not in inside for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))) and bright < 0.6:
                index = 0
            self.px[(x, y)] = r[index]
        return inside

    def picture(self):
        """The half-size picture. A dark outline goes around every part that does not already end in an edge colour."""
        image = Image.new("RGBA", (self.w, self.h), (0, 0, 0, 0))
        for (x, y), c in self.px.items():
            image.putpixel((x, y), (*c, 255))
        for y in range(self.h):
            for x in range(self.w):
                if (x, y) in self.px:
                    continue
                near = [self.px.get((x + dx, y + dy)) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
                if any(c is not None and c not in EDGES for c in near):
                    image.putpixel((x, y), (*OUTLINE, 255))
        return image


# ---------------------------------------------------------------- the five props, at half size

def trade_cart():
    d = Drawing(40, 24)
    # Far handle, darker.
    d.rod((6, 13), (0, 10), FAR, light=3, dark=1)
    # Canvas hood over hoops: an arch with folds, a bright rim at the open front, dark inside.
    cx, a = 12.5, 9.0
    for x in range(4, 22):
        top = round(12 - 11 * math.sqrt(max(0.0, 1 - ((x - cx) / a) ** 2)))
        for y in range(top, 12):
            if y == top or x in (4, 21):
                c = CANVAS[0]
            elif x in (19, 20):
                c = FAR[1] if y > top + 1 else FAR[2]  # Inside the hood, seen through the open front.
            elif x == 18:
                c = CANVAS[4] if y < 7 else CANVAS[3]  # The front rim.
            elif (x - 5) % 4 == 3:
                c = CANVAS[1]  # A hoop under the canvas.
            elif (x - 5) % 4 == 0:
                c = CANVAS[3] if y > top + 1 else CANVAS[4]
            else:
                c = CANVAS[2] if x > 11 else CANVAS[3]
                if y == top + 1:
                    c = CANVAS[4] if x < 12 else CANVAS[3]
            d.set(x, y, c)
    # Red band along the lower edge of the hood.
    for x in range(5, 21):
        d.set(x, 10, RED[4] if x < 9 else RED[3])
        d.set(x, 11, RED[1] if x in (8, 12, 16) else RED[2])
    # Crate: frame, two planks and a brace.
    d.box(23, 4, 31, 11, PALE, joints_y=(7,))
    d.paint(25, 6, ["...b.", "..b..", ".b...", "b...."], letters(PALE))
    d.set(24, 5, PALE[4])
    # Sack in front of the crate, tied at the neck, with a seam.
    d.round_part(lambda dr: (dr.ellipse([29, 5, 37, 13], fill=255), dr.rectangle([30, 9, 36, 11], fill=255)), SACK, base=0.6)
    d.paint(32, 2, ["ab", "dc", "ba", "cb"], letters(SACK))
    for y in (7, 8, 9):
        d.set(35, y, SACK[1])
    # Legs with feet, behind the bed.
    d.rod((6, 17), (6, 21), WOOD)
    d.rod((34, 17), (34, 21), WOOD)
    d.box(5, 21, 8, 23, WOOD)
    d.box(33, 21, 36, 23, WOOD)
    # The bed: planks with joints and iron nails.
    d.box(3, 12, 38, 16, WOOD, joints_x=(10, 17, 24, 31))
    for x in (5, 12, 19, 26, 33, 36):
        d.set(x, 14, IRON[3])
    # Near handle with a grip.
    d.rod((4, 13), (0, 11), WOOD, light=4, dark=1)
    d.set(0, 11, DARK[2])
    d.set(0, 12, DARK[1])
    # Near wheel: rim, eight spokes, brass hub. The gaps show what is behind.
    wx, wy = 22.5, 17.5
    for y in range(11, 24):
        for x in range(16, 30):
            dx, dy = x - wx, y - wy
            r = math.hypot(dx, dy)
            lit = (-dx * 0.55 - dy * 0.83) / max(r, 0.01)
            if 5.3 < r <= 6.2:
                d.set(x, y, WOOD[0])
            elif 4.3 < r <= 5.3:
                d.set(x, y, WOOD[4] if lit > 0.5 else WOOD[3] if lit > -0.1 else WOOD[2] if lit > -0.6 else WOOD[1])
            elif 3.6 < r <= 4.3:
                d.set(x, y, WOOD[0])
            elif r <= 3.6:
                spoke = abs(dx) < 1 or abs(dy) < 1 or abs(abs(dx) - abs(dy)) < 0.6
                if spoke:
                    d.set(x, y, WOOD[3] if dx < 0 or dy < 0 else WOOD[2])
    d.paint(21, 16, [".aa.", "aeda", "adca", ".aa."], letters(BRASS))
    return d.picture()


def notice_board():
    d = Drawing(24, 24)
    # The gable under the roof, set back, with a plank joint.
    for y in range(3, 8):
        for x in range(4, 20):
            if y >= round(abs(x - 11.5) * 0.5) + 3:
                d.set(x, y, FAR[1] if x != 11 else FAR[0])
    # Posts on feet.
    d.rod((2, 5), (2, 21), WOOD)
    d.rod((20, 5), (20, 21), WOOD)
    d.box(1, 21, 4, 23, WOOD)
    d.box(19, 21, 22, 23, WOOD)
    # The board: an inner frame and planks, with a sill under it so it has a thickness.
    d.box(4, 7, 19, 16, PALE, joints_y=(10, 13))
    d.box(3, 16, 20, 18, WOOD)
    # Sheets of paper with marks that are not writing, and pins.
    paper = letters(PAPER)
    d.paint(5, 9, ["aaaaa", "aedda", "abbda", "addda", "abbca", "aaaaa"], paper)
    d.paint(10, 8, ["aaaa", "aeea", "abba", "adca", "aaaa"], letters(NOTE))
    d.paint(14, 10, ["aaaaa", "aedda", "abbba", "addda", "abdca", "aaaaa"], paper)
    d.set(7, 9, RED[3])
    d.set(11, 8, BRASS[3])
    d.set(16, 10, RED[3])

    # Small red roof: a bright ridge row, shingle notches and a dark underside.
    for x in range(24):
        top = round(abs(x - 11.5) * 0.5)
        d.set(x, top, RED[0])
        d.set(x, top + 1, RED[4] if x < 12 else RED[3])
        d.set(x, top + 2, RED[1] if x % 3 == 0 else RED[2])
        d.set(x, top + 3, RED[0])
    return d.picture()


def store_sign():
    d = Drawing(16, 16)
    # Iron plate on the wall and a wooden arm.
    d.rod((0, 0), (0, 6), IRON, light=3, dark=1)
    d.rod((1, 0), (15, 0), WOOD, light=4, dark=1)
    d.set(0, 2, IRON[5])
    d.set(0, 5, IRON[5])
    # Twisted ropes.
    for y in (2, 3, 4):
        for x in (4, 12):
            d.set(x, y, SACK[3] if y % 2 == 0 else SACK[1])
    # The board, pale so that the chest stands out.
    d.box(2, 5, 14, 15, PALE)
    # The chest, darker wood: lid, seam with a brass lock, body.
    chest = letters(DARK)
    chest.update({"F": BRASS[3], "G": BRASS[1]})
    d.paint(4, 7, [
        ".aaaaaaa.",
        "aeeedddca",
        "adccccbba",
        "aaaaFaaaa",
        "acccGccba",
        "abbbbbbba",
        ".aaaaaaa.",
    ], chest)
    return d.picture()


def trestle():
    d = Drawing(24, 24)
    # Far legs, darker.
    d.rod((8, 13), (10, 23), FAR, light=3, dark=1)
    d.rod((15, 13), (13, 23), FAR, light=3, dark=1)
    # The beam and the two slanted near legs.
    d.box(1, 10, 22, 12, WOOD)
    d.rod((6, 13), (2, 23), WOOD, light=4, dark=1)
    d.rod((17, 13), (21, 23), WOOD, light=4, dark=1)
    # A red rag hanging over the left end of the beam.
    d.paint(0, 9, [
        ".bdd.",
        "bddcb",
        "bdcca",
        ".bcca",
        ".bcba",
        ".abba",
        "..aa.",
    ], letters(RED))
    # Two boards on top, the upper one shorter, with end grain at the right.
    d.box(0, 7, 19, 9, PALE, nails=((2, 8),))
    d.box(4, 4, 22, 6, PALE)
    d.set(21, 5, PALE[2])
    d.set(18, 8, PALE[2])
    # A hammer lying on the boards: dark handle, iron head.
    d.rod((5, 1), (11, 1), WOOD, light=2, dark=0)
    d.paint(12, 0, ["aaaa", "afda", "adca", "aaaa"], letters(IRON))
    return d.picture()


def tool_rack():
    d = Drawing(24, 16)
    # The rail on the wall, darker than the tools, with brass nails.
    d.box(0, 6, 23, 9, DARK)
    d.set(2, 7, BRASS[3])
    d.set(21, 7, BRASS[3])
    # Handles, each with a grip: leather, red cloth, a brass band.
    d.rod((3, 3), (3, 15), WOOD, light=4, dark=1)
    d.rod((10, 1), (10, 15), WOOD, light=4, dark=1)
    d.rod((19, 6), (19, 15), WOOD, light=4, dark=1)
    for y in (12, 13, 14):
        d.set(3, y, SACK[3] if y % 2 == 0 else SACK[2])
        d.set(4, y, SACK[1])
        d.set(10, y, RED[3] if y % 2 == 0 else RED[2])
        d.set(11, y, RED[1])
    d.set(19, 12, BRASS[3])
    d.set(20, 12, BRASS[1])
    iron = letters(IRON)
    # Pickaxe head: a curved bar with points bending down, a collar around the handle.
    d.paint(0, 0, [
        "..aaaa..",
        ".afedca.",
        "aeaddaba",
        "ab....ba",
        "a......a",
    ], iron)
    # Axe head: a socket around the handle, the blade to the right with a bright cutting edge.
    d.paint(9, 0, [
        "....aa.",
        "aaaadef",
        "adcbdef",
        "acbbcdf",
        "aaaacdf",
        "....bce",
        "....aad",
    ], iron)
    # Hammer head: a block, the striking face to the right.
    d.paint(17, 2, [
        "aaaaaaa",
        "afedcea",
        "adcbbca",
        "aaaaaaa",
    ], iron)
    return d.picture()


PROPS = {
    "TradeCart": (5, 3, trade_cart),
    "NoticeBoard": (3, 3, notice_board),
    "StoreSign": (2, 2, store_sign),
    "Trestle": (3, 3, trestle),
    "ToolRack": (3, 2, tool_rack),
}


def player_figure():
    """A plain grey stand-in of the player's size (20 x 42 game pixels), only for the size check. Not part of the art."""
    d = Drawing(10, 21)
    d.box(2, 0, 7, 5, IRON)
    d.box(2, 6, 7, 14, IRON)
    d.box(2, 15, 3, 20, IRON)
    d.box(6, 15, 7, 20, IRON)
    return d.picture()


def main(folder):
    os.makedirs(folder, exist_ok=True)
    pictures = {}
    for name, (tw, th, draw) in PROPS.items():
        half = draw()
        assert half.size == (tw * 8, th * 8), (name, half.size)
        full = half.resize((tw * 16, th * 16), Image.NEAREST)
        full.save(os.path.join(folder, f"{name}.png"))
        pictures[name] = full
        print(f"{name}.png {full.size[0]}x{full.size[1]}")

    gap, ground = 24, 16
    width = sum(p.size[0] for p in pictures.values()) + gap * (len(pictures) + 1)
    height = max(p.size[1] for p in pictures.values()) + gap + ground
    sheet = Image.new("RGBA", (width, height), (120, 168, 220, 255))
    ImageDraw.Draw(sheet).rectangle([0, height - ground, width, height], fill=(96, 70, 52, 255))
    x = gap
    for name, p in pictures.items():
        y = 8 if name in ("StoreSign", "ToolRack") else height - ground - p.size[1]
        sheet.alpha_composite(p, (x, y))
        x += p.size[0] + gap
    sheet.resize((width * 4, height * 4), Image.NEAREST).save(os.path.join(folder, "preview_x4.png"))

    figure = player_figure().resize((20, 42), Image.NEAREST)
    width += 40
    check = Image.new("RGBA", (width, height), (120, 168, 220, 255))
    dr = ImageDraw.Draw(check)
    for gx in range(0, width, 16):
        dr.line([(gx, 0), (gx, height)], fill=(104, 150, 202, 255))
    for gy in range(height - ground, -1, -16):
        dr.line([(0, gy), (width, gy)], fill=(104, 150, 202, 255))
    dr.rectangle([0, height - ground, width, height], fill=(96, 70, 52, 255))
    check.alpha_composite(figure, (8, height - ground - 42))
    x = 40
    for name, p in pictures.items():
        y = height - ground - 64 if name in ("StoreSign", "ToolRack") else height - ground - p.size[1]
        check.alpha_composite(p, (x, y))
        x += p.size[0] + gap
    check.save(os.path.join(folder, "size_check.png"))
    check.resize((width * 3, height * 3), Image.NEAREST).save(os.path.join(folder, "size_check_x3.png"))


if __name__ == "__main__":
    main(sys.argv[1])


INK = (43, 37, 33)


def hay_box():
    """A planter box of one row, built like those that the Dryad sells: a cover that hangs over the edge, one bright board, a dark bottom and small feet.
    Five pieces of one block: the left end, three for the middle, the right end."""
    dark, low, board, bright, top = (rgb(c) for c in ("#4c392f", "#694d3e", "#8e664c", "#a57a5a", "#b98d68"))
    straw = [rgb(c) for c in ("#6e5722", "#a08030", "#d3b04c", "#f0dc8e")]
    row = np.zeros((8, 40, 4), np.uint8)

    def put(x, y, w, h, color):
        row[y:y + h, x:x + w] = [*color[:3], 255]

    put(1, 0, 38, 7, dark)
    put(1, 6, 38, 1, INK)
    for x in (1, 38):  # The ends.
        put(x, 3, 1, 4, INK)
    for x in (2, 35):  # Feet.
        put(x, 7, 3, 1, INK)
    for x in range(2, 38):
        put(x, 4, 1, 1, (board, bright, bright, low, board, bright, top, board, low, bright, board)[x * 7 % 11])
        put(x, 5, 1, 1, low if x % 9 == 4 else dark)
    for x in range(0, 40):  # Straw on dry earth. It hangs down here and there.
        put(x, 0, 1, 1, straw[(x * 5 % 7) < 3])
        put(x, 1, 1, 1, straw[(2, 3, 2, 1, 2, 2, 3, 1, 2)[x * 4 % 9]])
        put(x, 2, 1, 1, (straw[1], low, straw[2], low, straw[0], straw[1], low)[x * 3 % 7])
        if x * 5 % 13 in (2, 6) and 2 < x < 37:
            put(x, 3, 1, 1, straw[x % 2])
    row[0, [0, 39]] = 0
    put(0, 1, 1, 2, straw[0])
    put(39, 1, 1, 2, straw[0])
    return [Image.fromarray(row[:, i * 8:i * 8 + 8].copy()) for i in range(5)]
