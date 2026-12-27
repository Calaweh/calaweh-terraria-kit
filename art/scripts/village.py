"""Houses, landmarks and small things of the five villages. Every house is put together from parts, so no two are the same.

One picture pixel is two pixels in the game; a block is 8 x 8 picture pixels. All sizes of houses are in blocks.
"""
import math
from dataclasses import dataclass

import numpy as np
from PIL import Image, ImageDraw

from materials import BLOCK, PATTERN, bricks, noise, rgb, stones

INK = (28, 20, 30)


@dataclass(frozen=True)
class Style:
    """What the houses of one village have in common. Ramps go from the outline to the brightest."""
    wall: str  # Texture of the wall behind the room: planks, boards, plaster, stones, bricks or logs.
    wall_colors: tuple
    frame: tuple  # Posts, beams and floors.
    roof: str  # thatch, shingles, tiles or slate.
    roof_colors: tuple
    pitch: float  # How steep: 1 is 45 degrees.
    overhang: float
    glow: str = "#ffcf7a"
    stilts: int = 0
    snow: bool = False
    moss: bool = False
    timber: bool = False  # Crossed beams on the wall.


WOOD = ("#2b1a1c", "#4d3026", "#6f4932", "#956843", "#bd8f5c")
STYLES = {
    "fishing": Style("boards", ("#26343f", "#48616c", "#64838b", "#86a6a8", "#b3cbc4"), ("#2a2228", "#54453f", "#7a6858", "#a08d74", "#c9b896"), "shingles", ("#0f2b3d", "#1b4c5e", "#2a7180", "#469aa0", "#84ccc2"), 0.75, 1.5, stilts=3),
    "farming": Style("plaster", ("#7a6650", "#c2ad88", "#ddcba4", "#efe2c0", "#fbf4dc"), WOOD, "thatch", ("#573a1c", "#8f6428", "#bd8d3a", "#dfb657", "#f7de8c"), 0.95, 2, timber=True),
    "market": Style("bricks", ("#4a2028", "#7d3a35", "#9d5142", "#bd6f54", "#dc9a74"), ("#2a1b24", "#4a3036", "#6b4844", "#92685a", "#bd9274"), "tiles", ("#4b1522", "#86262b", "#b83f33", "#dc6540", "#f79b62"), 0.8, 1.2),
    "forest": Style("logs", ("#241a1c", "#46322a", "#644935", "#866646", "#ae8b5e"), ("#1f1719", "#3d2b26", "#5b4231", "#7e6042", "#a5865a"), "shingles", ("#122b22", "#1f4a2e", "#33703a", "#5a9a48", "#9aca66"), 1.15, 1.8, "#c8f08a", moss=True),
    "mountain": Style("stones", ("#1f2430", "#3e4656", "#5a6474", "#7b8794", "#a7b3ba"), ("#211a20", "#43332f", "#644b3f", "#8a6a53", "#b5926f"), "slate", ("#1a2038", "#2f3b5c", "#475a80", "#6b82a6", "#a3bad0"), 1.3, 1.2, "#ffb35c", snow=True),
}


def ramp(colors):
    return np.array([rgb(c) for c in colors])


def surface(kind, width, height, colors, random):
    """A flat picture of a building material."""
    ys, xs = np.mgrid[0:height, 0:width]
    grain = random.random((height, width)) - 0.5
    oy, ox = random.integers(0, PATTERN, 2)
    if kind in ("planks", "boards", "logs"):
        size = 6 if kind == "logs" else 5
        along, across = (ys, xs) if kind == "boards" else (xs, ys)
        board = across // size
        tone = random.random(width + height)[board] * 0.3
        streak = noise(PATTERN, 4, int(ox))[(across * 3 + board * 17) % PATTERN, (along // 3 + board * 11) % PATTERN]
        value = 0.4 + tone + 0.3 * (streak - 0.5) + 0.05 * grain
        inside = across % size
        value = np.where(inside == 0, 0.05, np.where(inside == 1, value + 0.16, value))
        if kind == "logs":
            value = np.where(inside == size - 1, value - 0.2, value)
        seams = (along + (board * 37) % 41) % 41 == 0
        value = np.where(seams, 0.1, value)
    elif kind == "plaster":
        value = 0.62 + 0.42 * (noise(PATTERN, 12, int(ox))[(ys + oy) % PATTERN, xs % PATTERN] - 0.5) + 0.1 * grain
    elif kind == "bricks":
        row = ys // 4
        shifted = xs + (row % 2) * 4 + oy
        value = 0.45 + 0.35 * (np.random.default_rng(int(ox)).random(997)[(row * 31 + shifted // 8 * 7) % 997] - 0.5) + 0.08 * grain
        value = np.where(ys % 4 == 1, value + 0.12, value)
        value = np.where((ys % 4 == 0) | (shifted % 8 == 0), 0.08, value)
    else:
        value = SMALL_STONES[(ys + oy) % PATTERN, (xs + ox) % PATTERN] + 0.08 * grain
    index = np.clip((value * (len(colors) - 1)).round().astype(int), 0, len(colors) - 1)
    return colors[index]


SMALL_STONES = stones(230, 4)


class Drawing:
    """A picture with an alpha channel and a few ways to put parts on it. Origin at the top left, in pixels."""

    def __init__(self, width, height):
        self.pixels = np.zeros((height, width, 4))
        self.lights = []  # (x, y, color, reach in blocks)

    def fill(self, mask, colors):
        self.pixels[mask, :3] = colors[mask] if colors.ndim == 3 else colors
        self.pixels[mask, 3] = 255

    def area(self, x, y, w, h):
        mask = np.zeros(self.pixels.shape[:2], bool)
        mask[max(0, y):max(0, y + h), max(0, x):max(0, x + w)] = True
        return mask

    def beam(self, x, y, w, h, colors):
        """Wood with a light and a dark side."""
        x, y, w, h = (int(round(v)) for v in (x, y, w, h))
        if w <= 0 or h <= 0:
            return
        colors = ramp(colors) if not isinstance(colors, np.ndarray) else colors
        self.fill(self.area(x, y, w, h), colors[2])
        if w > h:
            self.fill(self.area(x, y, w, 1), colors[4])
            self.fill(self.area(x, y + h - 1, w, 1), colors[1])
            for i in range(x + 5, x + w - 2, 9):
                self.fill(self.area(i, y + h // 2, 4, 1), colors[1 + i % 2 * 2])
        else:
            self.fill(self.area(x, y, 1, h), colors[4])
            self.fill(self.area(x + w - 1, y, 1, h), colors[1])
            for i in range(y + 4, y + h - 2, 9):
                self.fill(self.area(x + w // 2, i, 1, 4), colors[1 + i % 2 * 2])

    def put(self, picture, x, floor):
        """Centre at x, standing on the pixel line `floor`."""
        part = np.array(picture, float)
        h, w = part.shape[:2]
        left, top = int(round(x - w / 2)), int(floor - h)
        for sy in range(h):
            for sx in np.flatnonzero(part[sy, :, 3] > 100):
                if 0 <= top + sy < self.pixels.shape[0] and 0 <= left + sx < self.pixels.shape[1]:
                    self.pixels[top + sy, left + sx] = part[sy, sx]

    def picture(self, ink=INK):
        solid = self.pixels[..., 3] > 0
        p = np.pad(solid, 1)
        near = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & ~solid
        out = self.pixels.copy()
        out[near] = [*ink, 255]
        return Image.fromarray(out.clip(0, 255).astype(np.uint8))


# Small things. All of them stand on their lower edge.

def small(width, height, rectangles, ink=INK):
    """From rectangles (x, y, w, h, color)."""
    d = Drawing(width + 2, height + 1)
    for x, y, w, h, color in rectangles:
        d.fill(d.area(x + 1, y + 1, w, h), rgb(color))
    return d.picture(ink)


def bed(random):
    cloth = [("#8f2f3d", "#c9515a", "#ec8b84"), ("#2b4f86", "#4a7fc0", "#8fbfe8"), ("#3c6b3a", "#62a04e", "#a8d47c"), ("#7a4a8a", "#a873b8", "#d6aee0")][random.integers(4)]
    return small(26, 11, [(0, 0, 2, 11, "#6f4932"), (0, 0, 1, 11, "#956843"), (24, 3, 2, 8, "#6f4932"), (2, 7, 22, 2, "#4d3026"), (2, 4, 22, 3, "#e8dfc8"), (3, 2, 6, 3, "#fff8e4"), (3, 4, 6, 1, "#cfc0a8"), (10, 3, 14, 4, cloth[1]), (10, 3, 14, 1, cloth[2]), (10, 6, 14, 1, cloth[0])])


def table(random):
    top = [(6, -0, 4, 3, "#c9634a"), (7, 0, 2, 1, "#f0a070")] if random.random() < 0.5 else [(6, 0, 2, 3, "#e8e0d0"), (10, 1, 5, 2, "#d0a050")]
    return small(20, 10, [*top, (0, 3, 20, 2, "#956843"), (0, 3, 20, 1, "#bd8f5c"), (2, 5, 2, 5, "#4d3026"), (16, 5, 2, 5, "#4d3026")])


def shelf(random):
    books = [(1 + i * 2, row * 6 + 1 + int(random.integers(2)), 2, 4, ["#b8433a", "#3f6fa8", "#d8a83c", "#5a9048", "#8a5a9a", "#d8ccb0"][random.integers(6)]) for row in range(3) for i in range(7) if random.random() < 0.85]
    return small(16, 19, [(0, 0, 16, 19, "#3d2620"), *books, *[(0, y, 16, 1, "#956843") for y in (0, 6, 12, 18)], (0, 0, 1, 19, "#956843"), (15, 0, 1, 19, "#6f4932")])


def barrel(random):
    return small(9, 11, [(1, 0, 7, 11, "#956843"), (0, 2, 9, 7, "#956843"), (2, 0, 2, 11, "#bd8f5c"), (6, 0, 2, 11, "#6f4932"), (0, 2, 9, 1, "#8b96a4"), (0, 8, 9, 1, "#5c6674")])


def crate(random):
    goods = ["#d8453a", "#e8a03c", "#7ab04c", "#d8d0b0"][random.integers(4)]
    return small(12, 10, [*[(1 + i * 3, i % 2, 3, 3, goods) for i in range(4)], *[(1 + i * 3, i % 2, 1, 1, "#fff0c8") for i in range(4)], (0, 3, 12, 7, "#956843"), (0, 3, 12, 1, "#bd8f5c"), (0, 6, 12, 1, "#4d3026"), (0, 9, 12, 1, "#6f4932")])


def pots(random):
    return small(16, 6, [(0, 1, 4, 5, "#b0603c"), (0, 1, 1, 5, "#d88a5c"), (6, 2, 4, 4, "#5a7f98"), (6, 2, 1, 4, "#8fb4c8"), (12, 0, 3, 6, "#c8b078"), (12, 0, 1, 6, "#ecd8a4")])


def stove(random):
    return small(15, 22, [(9, 0, 4, 12, "#3e4656"), (9, 0, 1, 12, "#7b8794"), (0, 10, 15, 12, "#5a6474"), (0, 10, 15, 1, "#a7b3ba"), (14, 11, 1, 11, "#3e4656"), (3, 14, 8, 6, "#2a1518"), (4, 16, 6, 4, "#e8642c"), (5, 17, 4, 3, "#ffc04c"), (6, 18, 2, 2, "#fff0a8")])


def anvil(random):
    return small(14, 9, [(0, 0, 14, 3, "#7b8794"), (0, 0, 14, 1, "#c8d2d8"), (4, 3, 6, 3, "#5a6474"), (2, 6, 10, 3, "#3e4656")])


def loom(random):
    return small(18, 19, [(0, 0, 2, 19, "#956843"), (16, 0, 2, 19, "#6f4932"), (0, 1, 18, 2, "#bd8f5c"), (2, 3, 14, 11, "#e8dcc0"), *[(2, y, 14, 1, c) for y, c in ((8, "#c9515a"), (10, "#4a7fc0"), (12, "#d8a83c"), (13, "#c9515a"))], *[(x, 3, 1, 5, "#b0a080") for x in range(3, 16, 2)], (0, 14, 18, 2, "#956843")])


def hay(random):
    return small(17, 12, [(1, 0, 15, 12, "#dfb657"), (0, 2, 17, 9, "#dfb657"), (1, 0, 15, 1, "#f7de8c"), *[(int(random.integers(1, 14)), int(random.integers(1, 11)), 3, 1, ["#bd8d3a", "#f7de8c"][i % 2]) for i in range(14)], (5, 0, 1, 12, "#8f6428"), (11, 0, 1, 12, "#8f6428")])


def hive(random):
    return small(12, 17, [(2, 0, 8, 2, "#bd8d3a"), (1, 2, 10, 9, "#dfb657"), *[(1, y, 10, 1, "#a87428") for y in (4, 7, 10)], (2, 2, 2, 8, "#f7de8c"), (5, 8, 2, 2, "#3a2014"), (0, 11, 12, 1, "#956843"), (2, 12, 1, 5, "#6f4932"), (9, 12, 1, 5, "#6f4932")])


def sheep(random):
    d = Drawing(24, 17)
    yy, xx = np.mgrid[0:17, 0:24]
    wool = np.zeros((17, 24), bool)
    for x, y, r in ((8, 7, 4.6), (12, 6, 4.6), (15, 7, 4.2), (6, 8, 3.4), (12, 9, 4)):
        wool |= np.hypot(xx - x, yy - y) < r
    for x in (7, 14):
        d.fill(d.area(x, 11, 2, 5), rgb("#4a3a3c"))
    d.fill(wool, rgb("#e8e2d4"))
    d.fill(wool & (yy > 9), rgb("#b8aeb0"))
    d.fill(wool & (yy < 4), rgb("#ffffff"))
    d.fill(wool & ((xx * 3 + yy * 5) % 11 == 0), rgb("#cfc6c0"))
    d.fill(d.area(17, 5, 5, 5), rgb("#5a484a"))
    d.fill(d.area(17, 5, 5, 1), rgb("#806a68"))
    d.fill(d.area(20, 6, 1, 1), rgb("#f8f8f8"))
    return d.picture()


def fence(random, length=16):
    return small(length, 9, [(0, 2, length, 2, "#956843"), (0, 2, length, 1, "#bd8f5c"), (0, 6, length, 1, "#6f4932"), *[(x, 0, 2, 9, "#bd8f5c") for x in range(1, length, 7)], *[(x + 1, 0, 1, 9, "#6f4932") for x in range(1, length, 7)]])


def lamp_post(random, colors=("#3a3444", "#6a6478"), light="#ffdc8a"):
    return small(9, 31, [(4, 7, 1, 24, colors[1]), (5, 7, 1, 24, colors[0]), (2, 29, 6, 2, colors[0]), (1, 0, 7, 1, colors[1]), (2, 1, 5, 6, light), (3, 2, 3, 4, "#fff8d8"), (4, 1, 1, 6, colors[0]), (1, 7, 7, 1, colors[0])])


def sign(random):
    return small(17, 19, [(7, 3, 3, 16, "#6f4932"), (7, 3, 1, 16, "#956843"), (0, 1, 15, 6, "#bd8f5c"), (15, 2, 2, 4, "#bd8f5c"), (0, 6, 15, 1, "#6f4932"), (2, 3, 4, 1, "#4d3026"), (7, 3, 5, 1, "#4d3026"), (3, 9, 13, 5, "#956843"), (5, 11, 7, 1, "#4d3026")])


def well(random):
    d = Drawing(34, 36)
    for i in range(9):
        d.fill(d.area(2 + 13 - i * 13 // 8, i + 1, 4 + i * 26 // 8, 1), rgb(["#dc6540", "#b83f33"][i % 3 == 2]))
    d.beam(6, 10, 2, 16, WOOD)
    d.beam(26, 10, 2, 16, WOOD)
    d.beam(5, 12, 24, 2, WOOD)
    d.fill(d.area(16, 14, 1, 6), rgb("#d8c8a0"))
    d.beam(14, 19, 5, 5, WOOD)
    wall = surface("stones", 28, 11, ramp(STYLES["mountain"].wall_colors), random)
    d.pixels[25:36, 3:31, :3], d.pixels[25:36, 3:31, 3] = wall, 255
    d.fill(d.area(2, 24, 30, 2), rgb("#a7b3ba"))
    return d.picture()


def stall(random, colors):
    d = Drawing(46, 36)
    for x in (3, 41):
        d.beam(x, 8, 2, 28, WOOD)
    for i in range(44):
        stripe = i // 6 % 2
        tone = rgb(colors[stripe])
        for y in range(3, 13):
            d.pixels[y, i + 1] = [*(tone * (1.12 if y < 5 else 0.86 if y > 9 else 1)), 255]
        if i % 6 not in (0, 5):
            d.pixels[13:15, i + 1] = [*(tone * 0.8), 255]
    d.beam(1, 24, 44, 3, WOOD)
    board = surface("boards", 40, 9, ramp(WOOD), random)
    d.pixels[27:36, 3:43, :3], d.pixels[27:36, 3:43, 3] = board, 255
    goods = ["#d8453a", "#e8a03c", "#7ab04c", "#a85ab0", "#e8d8a0", "#5a9ac8"]
    for x in range(5, 40, 9):
        tone = rgb(goods[random.integers(6)])
        for i, (dx, dy) in enumerate(((0, 0), (3, 0), (1, -2), (4, -2), (2, -4))):
            d.fill(d.area(x + dx, 22 + dy, 3, 2), tone * (0.85 + 0.1 * (i % 3)))
            d.fill(d.area(x + dx, 22 + dy, 1, 1), tone * 0.4 + 150)
    return d.picture()


def net_rack(random):
    d = Drawing(34, 25)
    yy, xx = np.mgrid[0:25, 0:34]
    sag = 5 + 9 * (1 - ((xx - 17) / 15.0) ** 2)
    net = (xx > 3) & (xx < 31) & (yy > 3) & (yy < sag + 8) & (((xx + yy) % 4 == 0) | ((xx - yy) % 4 == 0))
    d.beam(2, 1, 2, 24, WOOD)
    d.beam(30, 1, 2, 24, WOOD)
    d.beam(1, 2, 32, 2, WOOD)
    out = d.picture()
    pixels = np.array(out)
    pixels[net] = [214, 196, 150, 255]
    for x in (8, 17, 25):
        pixels[int(sag[0, x]) + 6:int(sag[0, x]) + 9, x:x + 3] = [226, 92, 60, 255]
    return Image.fromarray(pixels)


def cart(random):
    d = Drawing(28, 20)
    d.fill(d.area(3, 4, 21, 8), rgb("#5a6474"))
    d.fill(d.area(3, 4, 21, 1), rgb("#a7b3ba"))
    d.fill(d.area(3, 11, 21, 1), rgb("#3e4656"))
    for i in range(9):
        tone = [rgb("#e8843c"), rgb("#7b8794"), rgb("#ffc862")][i % 3]
        d.fill(d.area(4 + i * 2, 2 - i % 2 + (i in (0, 8)), 3, 3), tone)
    yy, xx = np.mgrid[0:20, 0:28]
    for x in (8, 19):
        r = np.hypot(xx - x, yy - 15)
        d.fill(r < 4, rgb("#43332f"))
        d.fill(r < 2.6, rgb("#8a6a53"))
        d.fill(r < 1, rgb("#d0d8dc"))
    return d.picture()


def wheat(random):
    """One block of a ripe field."""
    d = Drawing(12, 17)
    for i in range(5):
        x, h = 1 + i * 2 + int(random.integers(2)), int(random.integers(11, 16))
        d.fill(d.area(x, 17 - h + 4, 1, h - 4), rgb("#a8862e"))
        d.fill(d.area(x, 17 - h, 2, 5), rgb("#e8bc48"))
        d.fill(d.area(x, 17 - h, 1, 4), rgb("#ffe88e"))
    return Image.fromarray(d.pixels.astype(np.uint8))


def cabbages(random):
    d = Drawing(12, 8)
    yy, xx = np.mgrid[0:8, 0:12]
    r = np.hypot((xx - 5.5) / 1.2, yy - 5)
    d.fill(r < 3.6, rgb("#3f7f3c"))
    d.fill(np.hypot((xx - 5) / 1.2, yy - 4.4) < 2.5, rgb("#74b850"))
    d.fill(np.hypot((xx - 4.5) / 1.2, yy - 3.8) < 1.3, rgb("#c4e88a"))
    return d.picture((22, 48, 34))


def flowers(random):
    d = Drawing(12, 9)
    for i in range(4):
        x, h = 1 + i * 3, int(random.integers(4, 8))
        d.fill(d.area(x, 9 - h, 1, h), rgb("#3f8a3c"))
        d.fill(d.area(x - 1, 8 - h, 3, 2), rgb(["#f06a7a", "#ffd24c", "#f8f4ff", "#b07af0"][random.integers(4)]))
        d.fill(d.area(x, 8 - h, 1, 1), rgb("#fff4b0"))
    return Image.fromarray(d.pixels.astype(np.uint8))


def lantern(random, light):
    return small(7, 10, [(3, 0, 1, 3, "#3a3444"), (1, 3, 5, 1, "#6a6478"), (1, 4, 5, 5, light), (2, 5, 3, 3, "#fff8d8"), (1, 9, 5, 1, "#3a3444")])


def villager(random, hat=None):
    """Only to show how large people are. In the game they are drawn like players."""
    skin = ["#f2c4a0", "#d99a72", "#9a6446", "#f7d4b8"][random.integers(4)]
    hair = ["#3a2418", "#8a5428", "#d8a848", "#b8482c", "#5a5a68"][random.integers(5)]
    shirt = ["#b8433a", "#3f6fa8", "#5a9048", "#c88a34", "#8a5a9a", "#d8ccb0"][random.integers(6)]
    legs = ["#3a4668", "#5a4232", "#4a4a52"][random.integers(3)]
    dark = lambda c: "#%02x%02x%02x" % tuple(int(v * 0.72) for v in rgb(c))
    parts = [(2, 1, 7, 7, skin), (1, 0, 8, 3, hair), (1, 2, 2, 5, hair), (7, 4, 1, 2, "#2a1b24"), (2, 8, 6, 6, shirt), (2, 8, 2, 6, dark(shirt)), (4, 9, 2, 5, shirt), (4, 13, 2, 1, skin), (2, 14, 6, 1, "#4d3026"), (2, 15, 2, 4, dark(legs)), (6, 15, 2, 4, legs), (2, 19, 3, 1, "#2a1b24"), (6, 19, 3, 1, "#2a1b24")]
    if hat:
        parts += [(0, 1, 11, 1, hat), (2, -1, 6, 2, hat)]
    picture = small(11, 20, parts)
    return picture.transpose(Image.FLIP_LEFT_RIGHT) if random.random() < 0.5 else picture


# Houses.

def outline_of_roof(shape, left, right, eaves, pitch, random):
    """Corners of the upper edge from left to right, in pixels."""
    width, middle = right - left, (left + right) / 2
    if shape == "shed":
        rise = width * pitch * 0.45
        return [(left, eaves), (right, eaves - rise)] if random.random() < 0.5 else [(left, eaves - rise), (right, eaves)]
    if shape == "hip":
        flat = width * random.uniform(0.2, 0.36) / 2
        top = eaves - (width / 2 - flat) * pitch
        return [(left, eaves), (middle - flat, top), (middle + flat, top), (right, eaves)]
    if shape == "gambrel":
        knee = width * 0.17
        high = eaves - knee * pitch * 1.7
        return [(left, eaves), (left + knee, high), (middle, high - (width / 2 - knee) * pitch * 0.55), (right - knee, high), (right, eaves)]
    if shape == "swept":  # Curved like a hat.
        top = eaves - width / 2 * pitch
        curve = [(t, t ** 1.45) for t in np.linspace(0, 1, 7)]
        return [(left + width / 2 * a, eaves - (eaves - top) * b) for a, b in curve] + [(right - width / 2 * a, eaves - (eaves - top) * b) for a, b in curve[-2::-1]]
    top = eaves - width / 2 * pitch
    shift = random.choice([0, 0, -0.12, 0.12]) * width if shape == "gable" else 0
    return [(left, eaves), (middle + shift, top), (right, eaves)]


def paint_roof(d, points, style, thick, random):
    height, width = d.pixels.shape[:2]
    ys, xs = np.mgrid[0:height, 0:width]
    colors = ramp(style.roof_colors)
    px, py = zip(*points)
    top = np.interp(np.arange(width), px, py, left=1e6, right=1e6)
    under = ys - top[None, :]
    slope = np.gradient(np.interp(np.arange(width), px, py))
    thickness = thick * np.sqrt(1 + slope ** 2)
    if style.roof == "thatch":
        thickness = thickness + 3 * noise(PATTERN, 3, int(random.integers(99)))[0, np.arange(width) % PATTERN]
    mask = (under >= 0) & (under < thickness[None, :])
    share = under / np.maximum(thickness[None, :], 1)
    if style.roof == "thatch":
        flow = xs - under * np.sign(slope)[None, :] * 0.8
        value = 0.62 - share * 0.4 + 0.75 * (np.random.default_rng(7).random(4096)[(flow.astype(int) * 7 + (under // 5).astype(int) * 131) % 4096] - 0.5)
        value = np.where((under.astype(int) % 7 == 6), value - 0.25, value)
    else:
        high = {"tiles": 5, "slate": 4, "shingles": 5}[style.roof]
        wide = {"tiles": 5, "slate": 7, "shingles": 6}[style.roof]
        row = (under // high).astype(int)
        along = xs + row * (wide // 2) + (row * 13) % 3
        cell = np.random.default_rng(int(random.integers(999))).random(4096)[(along // wide * 31 + row * 97) % 4096]
        value = 0.56 + (cell - 0.5) * (0.5 if style.roof != "tiles" else 0.28) - share * 0.22
        inside = under - row * high
        value = np.where(inside < 1, value + 0.22, np.where(inside >= high - 1, value - 0.34, value))
        value = np.where(along % wide == 0, value - 0.3, value)
        if style.roof == "tiles":
            value = np.where(along % wide == 2, value + 0.14, value)
    value = np.where(under < 1, 1, value)
    value = value - np.where(slope[None, :] > 0.05, 0.1, 0)  # The side away from the sun.
    index = np.clip((value * 4).round().astype(int), 0, 4)
    d.fill(mask, colors[index])
    if style.moss:
        grow = noise(PATTERN, 6, int(random.integers(99)))[ys % PATTERN, xs % PATTERN]
        d.fill(mask & (grow > 0.63) & (share < 0.75), rgb("#6fae3e"))
        d.fill(mask & (grow > 0.7) & (share < 0.6), rgb("#b4dc62"))
    if style.snow:
        deep = 3 + 4 * noise(PATTERN, 8, int(random.integers(99)))[0, np.arange(width) % PATTERN]
        snow = (under >= -2) & (under < deep[None, :])
        d.fill(snow, rgb("#e8f2fb"))
        d.fill(snow & (under >= deep[None, :] - 1.5), rgb("#a9c3e0"))
        d.fill(snow & (under < 0), rgb("#ffffff"))
    return top + thickness


def window(d, x, y, w, h, style, random, is_lit):
    frame = ramp(style.frame)
    d.fill(d.area(x - 1, y - 1, w + 2, h + 2), frame[1])
    glass = rgb("#ffd98a") if is_lit else rgb("#9fd4ee")
    d.fill(d.area(x, y, w, h), glass)
    d.fill(d.area(x, y, w, h // 3), glass * 0.6 + 100)
    d.fill(d.area(x + w // 2, y, 1, h), frame[3])
    d.fill(d.area(x, y + h // 2, w, 1), frame[3])
    d.fill(d.area(x - 2, y + h + 1, w + 4, 2), frame[4])
    if random.random() < 0.55:
        for i in range(x - 1, x + w + 1, 2):
            d.fill(d.area(i, y + h - 1, 2, 2), rgb("#4f9a44"))
            d.fill(d.area(i, y + h - 2 - i % 2, 1, 1), rgb(["#f06a7a", "#ffd24c", "#f8f4ff"][random.integers(3)]))


def house(style, random, width=None, floors=None, shape=None, furniture=()):
    """`furniture`: functions for the ground floor; upstairs there are beds. Returns the picture, its lights and how far the ground is above its lower edge."""
    B = BLOCK
    width = width or int(random.integers(9, 15))
    floors = floors or (2 if random.random() < 0.4 else 1)
    shape = shape or random.choice({"thatch": ["hip", "gable", "swept"], "tiles": ["gable", "gambrel", "hip"], "slate": ["gable", "swept"], "shingles": ["gable", "gambrel", "shed", "swept"]}[style.roof])
    storey = 6 * B
    over = int(style.overhang * B)
    margin = over + 2 * B
    roof_high = int(width * B * 0.75 * style.pitch) + 4 * B
    base = style.stilts * B
    d = Drawing(width * B + 2 * margin, roof_high + floors * storey + B + base)
    x0, x1 = margin, margin + width * B
    ground = roof_high + floors * storey  # The upper side of the floor.
    eaves = ground - floors * storey
    frame, wall_colors = ramp(style.frame), ramp(style.wall_colors)

    # The chimney stands behind the roof.
    smoke = None
    if random.random() < 0.65 and shape != "shed":
        cx = int(x0 + (x1 - x0) * random.choice([0.24, 0.76]))
        stone = surface("bricks" if style.roof == "tiles" else "stones", 9, roof_high, ramp(STYLES["mountain" if style.roof != "tiles" else "market"].wall_colors), random)
        high = int(eaves - width * B * 0.5 * style.pitch * 0.72) - 8
        d.pixels[high:eaves, cx:cx + 9, :3], d.pixels[high:eaves, cx:cx + 9, 3] = stone[:eaves - high], 255
        d.fill(d.area(cx - 1, high, 11, 2), rgb("#a7a0a4"))
        smoke = (cx + 4, high)

    points = outline_of_roof(shape, x0 - over, x1 + over, eaves + int(over * style.pitch * 0.6), style.pitch, random)
    xs = np.arange(d.pixels.shape[1])
    line = np.interp(xs, *zip(*points), left=1e6, right=1e6)

    # The wall behind the rooms, up to the roof.
    ys = np.arange(d.pixels.shape[0])[:, None]
    room = (ys >= line[None, :] + 3) & (ys < ground) & (xs >= x0) & (xs < x1)
    back = surface(style.wall, d.pixels.shape[1], d.pixels.shape[0], wall_colors, random)
    d.fill(room, back * 0.8)
    if style.timber:
        for i in range(x0, x1, 5 * B):
            d.beam(i, eaves, 3, ground - eaves, frame)
        for k in range(floors):
            y = ground - k * storey
            for i in range(x0, x1 - 5 * B + 1, 10 * B):
                for t in range(5 * B):  # Slanting beams.
                    yy = y - 3 - int(t * (storey - 6) / (5 * B))
                    d.fill(d.area(i + t, yy, 1, 3) & room, frame[2])
                    d.fill(d.area(i + t, yy, 1, 1) & room, frame[4])
    d.pixels[~room & (d.pixels[..., 3] > 0) & (ys > line[None, :] + 3) & (ys >= eaves)] = 0

    # Windows, beds and lamps.
    for k in range(floors):
        y = ground - k * storey
        count = max(1, (width - 3) // 5)
        for i in range(count):
            wx = int(x0 + (x1 - x0) * (i + 0.5) / count) - 6
            window(d, wx, y - 33, 12, 13, style, random, random.random() < 0.3)
        inner = [bed, *(shelf, pots)[:max(0, (width - 7) // 4)]] if k == floors - 1 and floors > 1 else [*furniture, *([bed] if floors == 1 else [])]
        space = (x1 - x0 - 3 * B) / max(1, len(inner))
        for i, thing in enumerate(inner):
            picture = thing(random)
            d.put(picture, x0 + 1.5 * B + space * (i + 0.5), y)
        lx = (x0 + x1) // 2 + int(random.integers(-6, 7))
        d.put(lantern(random, style.glow), lx, y - storey + 18)
        d.lights.append((lx, y - storey + 14, style.glow, 4.5))

    # Floors and outer walls, one block thick. The doors are open.
    for k in range(floors + 1):
        y = ground - k * storey
        planks = surface("planks", x1 - x0, B if k == 0 else 5, frame, random)
        h = planks.shape[0]
        d.pixels[y:y + h, x0:x1, :3], d.pixels[y:y + h, x0:x1, 3] = planks, 255
        d.fill(d.area(x0, y, x1 - x0, 1), frame[4])
    solid = {"stones": "stones", "bricks": "bricks"}.get(style.wall)
    outer = surface(solid or "logs", d.pixels.shape[1], d.pixels.shape[0], wall_colors if solid else frame, random)
    for side, x in enumerate((x0, x1 - 6)):
        here = d.area(x, eaves - 4, 6, ground - eaves + 4)
        here[ground - 3 * B:ground, x:x + 6] = False
        d.fill(here, outer)
        d.fill(d.area(x, eaves - 4, 1, ground - eaves + 4 - 3 * B), frame[4])
        d.beam(x - 1, ground - 3 * B - 3, 8, 3, frame)
        leaf = surface("boards", 5, 3 * B, frame, random)  # The open door seen from its side.
        lx = x - 5 if side == 0 else x + 6
        d.pixels[ground - 3 * B:ground, lx:lx + 5, :3], d.pixels[ground - 3 * B:ground, lx:lx + 5, 3] = leaf, 255
        d.fill(d.area(lx + (1 if side == 0 else 3), ground - 12, 1, 2), rgb("#ffd24c"))
    bottom = paint_roof(d, points, style, 9 if style.roof != "thatch" else 12, random)

    # Shadow below the roof.
    shade = room & (ys >= bottom[None, :]) & (ys < bottom[None, :] + 6)
    d.pixels[shade, :3] *= 0.72
    if style.stilts:
        for x in range(x0 + 2, x1 - 3, 3 * B):
            d.beam(x, ground + B, 4, base, frame)
        d.beam(x0, ground + B + base // 3, x1 - x0, 2, frame)
    return d, smoke, base + B


# Landmarks.

def tower(random, colors, wall, width, height, narrow=0.8):
    """A round tower that gets thinner. Returns a drawing with room above it."""
    d = Drawing(width + 40, height + 70)
    ys, xs = np.mgrid[0:height + 70, 0:width + 40]
    half = width / 2 * (narrow + (1 - narrow) * (ys - 70) / height)
    across = (xs - (width / 2 + 20)) / half
    mask = (np.abs(across) < 1) & (ys >= 70)
    value = surface(wall, width + 40, height + 70, ramp(colors), random)
    d.fill(mask, value * (1.08 - 0.42 * np.clip(across + 0.15, 0, 1) - 0.12 * np.clip(-across - 0.6, 0, 1))[..., None])
    return d, across, mask


def lighthouse(random):
    d, across, mask = tower(random, ("#8a7f80", "#d8cfc8", "#ece6dc", "#f8f4ec", "#ffffff"), "bricks", 52, 200, 0.62)
    ys, xs = np.mgrid[0:270, 0:92]
    curved = ys + 4 * across ** 2
    for y in (92, 156, 220):
        band = mask & (curved > y) & (curved < y + 26)
        d.pixels[band, :3] = d.pixels[band, :3] * np.array([0.86, 0.32, 0.27])
    d.beam(22, 66, 48, 5, WOOD)
    for x in range(23, 70, 6):
        d.beam(x, 57, 1, 9, ("#2a2a38",) * 5)
    d.fill(d.area(22, 56, 48, 2), rgb("#4a4a5c"))
    d.fill(d.area(33, 36, 26, 30), rgb("#ffe49a"))
    d.fill(d.area(39, 42, 14, 24), rgb("#fffbe0"))
    for x in (33, 41, 50, 58):
        d.fill(d.area(x, 36, 1, 30), rgb("#4a4a5c"))
    for i in range(20):
        half = 2 + i * 0.95
        d.fill(d.area(int(46 - half), 16 + i, int(half * 2), 1), rgb("#e0583f" if i % 5 else "#9d3430"))
    d.fill(d.area(45, 8, 2, 9), rgb("#d8b04c"))
    for y in (110, 178):
        window(d, 41, y, 9, 13, STYLES["market"], np.random.default_rng(2), True)
    d.beam(37, 240, 18, 30, WOOD)
    d.fill(d.area(51, 254, 2, 2), rgb("#ffd24c"))
    d.lights.append((46, 50, "#ffe9a8", 16))
    return d


def windmill(random):
    d, across, mask = tower(random, STYLES["farming"].wall_colors, "plaster", 74, 130, 0.62)
    s = STYLES["farming"]
    ys, xs = np.mgrid[0:200, 0:114]
    stone = surface("stones", 114, 200, ramp(STYLES["mountain"].wall_colors), random)
    low = mask & (ys > 172)
    d.pixels[low, :3] = stone[low]
    top = np.interp(np.arange(114), [30, 40, 57, 74, 84], [80, 54, 44, 54, 80], left=999, right=999)
    d.fill((ys > top[None, :]) & (ys < 80), surface("boards", 114, 200, ramp(WOOD), random) * 0.8)
    paint_roof(d, [(22, 84), (38, 52), (57, 40), (76, 52), (92, 84)], s, 11, random)
    for y in (100, 138):
        window(d, 51, y, 12, 13, s, random, False)
        d.beam(28 if y > 120 else 32, y + 20, 58 if y > 120 else 50, 3, WOOD)
    d.beam(47, 172, 20, 28, WOOD)
    big = Drawing(190, 260)
    big.pixels[60:260, 38:152] = d.pixels
    middle = (95, 134)
    yy, xx = np.mgrid[0:260, 0:190]
    for angle in np.deg2rad([22, 112, 202, 292]):
        u = (xx - middle[0]) * math.cos(angle) + (yy - middle[1]) * math.sin(angle)
        v = -(xx - middle[0]) * math.sin(angle) + (yy - middle[1]) * math.cos(angle)
        cloth = (u > 16) & (u < 88) & (v > 1) & (v < 17)
        big.fill(cloth, np.where((((u // 9).astype(int)) % 2 == 0)[..., None], rgb("#f4ead0"), rgb("#e4d4b0")))
        big.fill(cloth & ((u % 9 < 1.1) | (v > 15.6) | (np.abs(v - 9) < 0.6)), rgb("#956843"))
        big.fill((u > 0) & (u < 90) & (np.abs(v) < 1.8), rgb("#6f4932"))
        big.fill((u > 0) & (u < 90) & (v > -1.8) & (v < -0.8), rgb("#bd8f5c"))
    hub = np.hypot(xx - middle[0], yy - middle[1])
    big.fill(hub < 6, rgb("#4d3026"))
    big.fill(hub < 4, rgb("#956843"))
    big.fill(hub < 1.5, rgb("#f0d080"))
    return big


def clock_tower(random):
    s = STYLES["market"]
    d = Drawing(104, 268)
    paint_roof(d, [(16, 68), (30, 44), (52, 4), (74, 44), (88, 68)], s, 60, random)
    d.pixels[74:] = 0
    wall = surface("bricks", 56, 200, ramp(s.wall_colors), random)
    d.pixels[68:268, 24:80, :3], d.pixels[68:268, 24:80, 3] = wall, 255
    d.pixels[68:268, 66:80, :3] *= 0.78
    for x in (24, 76):
        for y in range(68, 268, 10):
            d.fill(d.area(x, y, 6 if y // 10 % 2 else 4, 5), rgb("#dccbb0"))
    for y in (64, 128, 206):
        d.beam(20, y, 64, 5, ("#8a7864", "#a8957c", "#cdb99a", "#e4d4b4", "#fbf0d4"))
    d.fill(d.area(51, 0, 2, 8), rgb("#ffd24c"))
    ys, xs = np.mgrid[0:268, 0:104]
    r = np.hypot(xs - 52, ys - 97)
    d.fill(r < 23, rgb("#5a3a2c"))
    d.fill(r < 21, rgb("#e8b84c"))
    d.fill(r < 18.5, rgb("#fff6dc"))
    d.fill((r < 18.5) & (xs + ys > 156), rgb("#ecdcb8"))
    for i in range(12):
        a = i * math.pi / 6
        d.fill(d.area(int(52 + 15.5 * math.sin(a)) - 1, int(97 - 15.5 * math.cos(a)) - 1, 2, 2 if i % 3 else 3), rgb("#5a3a2c"))
    for a, length, w in ((-1.05, 9, 2), (0.9, 14, 1)):
        for t in np.linspace(0, length, 40):
            d.fill(d.area(int(52 + t * math.sin(a)), int(97 - t * math.cos(a)), w, w), rgb("#2a1b24"))
    for x in (34, 58):
        window(d, x, 146, 12, 26, s, random, True)
    d.fill(((np.abs(xs - 52) < 13) & (ys > 232)) | (np.hypot(xs - 52, ys - 233) < 13), rgb("#2a1b24"))
    door = ((np.abs(xs - 52) < 11) & (ys > 232)) | (np.hypot(xs - 52, ys - 233) < 11)
    d.fill(door, surface("boards", 104, 268, ramp(WOOD), random))
    d.lights.append((52, 97, "#ffe0a0", 6))
    return d


def fountain(random):
    d = Drawing(64, 44)
    ys, xs = np.mgrid[0:44, 0:64]
    pale = ramp(("#5a6474", "#8794a4", "#adb9c2", "#cdd6da", "#f0f4f2"))
    for x, y, w, h in ((4, 32, 56, 10), (28, 14, 8, 20), (17, 13, 30, 4)):
        d.pixels[y:y + h, x:x + w, :3], d.pixels[y:y + h, x:x + w, 3] = surface("stones", w, h, pale, random), 255
        d.fill(d.area(x - 1, y, w + 2, 2), pale[4])
    d.fill(d.area(2, 41, 60, 3), pale[1])
    for i in range(-24, 25):
        for start, reach in ((3, 13), (14, 24)):
            t = abs(i) / reach
            if t <= 1:
                y = int(3 + 26 * t * t) if start == 3 else int(13 + 18 * max(0, t - 0.55) / 0.45)
                d.fill(d.area(32 + i, y, 1, 2 + (i % 3 == 0)), rgb("#c8f0ff" if i % 2 else "#7ac8ee"))
    d.fill(d.area(7, 30, 50, 2), rgb("#6cc0e8"))
    return d.picture((40, 52, 74))


def bell_gate(random):
    """The entrance to the mine, with a bell above it."""
    s = STYLES["mountain"]
    d = Drawing(120, 118)
    ys, xs = np.mgrid[0:118, 0:120]
    arch = ((np.abs(xs - 60) < 26) & (ys > 78)) | (np.hypot(xs - 60, ys - 79) < 26)
    stone = surface("stones", 120, 118, ramp(s.wall_colors), random)
    body = (np.abs(xs - 60) < 44 - np.clip(60 - ys, 0, 40) * 0.5) & (ys > 38)
    d.fill(body, stone)
    d.fill(arch, rgb("#14101c"))
    d.fill(arch & (np.hypot(xs - 60, (ys - 118) * 0.8) < 30), rgb("#3a2420"))
    d.fill(arch & (np.hypot(xs - 60, (ys - 118)) < 15), rgb("#8a4a24"))
    rim = (((np.abs(xs - 60) < 31) & (ys > 78)) | (np.hypot(xs - 60, ys - 79) < 31)) & ~arch & (ys > 40)
    d.fill(rim, stone * 0.5 + 90)
    for x in (36, 80):
        d.beam(x, 62, 5, 56, s.frame)
    d.beam(32, 60, 57, 6, s.frame)
    for x in (46, 71):
        d.beam(x, 12, 4, 28, s.frame)
    paint_roof(d, [(36, 22), (60, 2), (84, 22)], s, 8, random)
    bell = (ys > 22) & (ys < 37) & (np.abs(xs - 60) < 4 + np.clip(ys - 24, 0, 13) * 0.42)
    d.fill(bell, rgb("#d89c34"))
    d.fill(bell & (xs < 58), rgb("#ffe08a"))
    d.fill(bell & (xs > 63), rgb("#96601e"))
    d.fill(d.area(59, 37, 3, 3), rgb("#6a4018"))
    d.lights.append((60, 100, "#ff9c4c", 9))
    return d


def great_tree(random, leaves):
    """The tree in the middle of the forest village, with a house in it. `leaves` draws a cloud of leaves."""
    d = Drawing(330, 380)
    ys, xs = np.mgrid[0:380, 0:330]
    bark = ("#1f1517", "#3d2a26", "#5a4032", "#7c5b42", "#a68258")
    colors = ramp(bark)

    def branch(points, widths):
        for (ax, ay, aw), (bx, by, bw) in zip([(*p, w) for p, w in zip(points, widths)], [(*p, w) for p, w in zip(points, widths)][1:]):
            length = math.hypot(bx - ax, by - ay)
            t = np.clip(((xs - ax) * (bx - ax) + (ys - ay) * (by - ay)) / length ** 2, 0, 1)
            off = (xs - ax - t * (bx - ax)) * (by - ay) / length - (ys - ay - t * (by - ay)) * (bx - ax) / length
            r = (aw + (bw - aw) * t) / 2
            wave = 2.2 * np.sin(ys / 13.0 + xs / 31.0)
            mask = np.hypot(xs - ax - t * (bx - ax), ys - ay - t * (by - ay)) < r + wave * 0.5
            side = -np.sign(by - ay if by != ay else 1) * off / np.maximum(r, 1)
            ridge = noise(PATTERN, 4, 5)[(ys // 5) % PATTERN, (xs + wave).astype(int) * 2 % PATTERN]
            value = 0.5 + 0.34 * np.where(by > ay, side, -side) * -1 * -1 + 0.55 * (ridge - 0.5)
            d.fill(mask, colors[np.clip((value * 4).round().astype(int), 0, 4)])

    back = [leaves(random, 150, 80) for _ in range(3)]
    for picture, x, y in zip(back, (80, 245, 165), (120, 110, 90)):
        dark = np.array(picture, float)
        dark[..., :3] *= 0.62
        d.put(Image.fromarray(dark.astype(np.uint8)), x, y + 20)
    branch([(165, 380), (160, 300), (168, 200), (162, 110)], (84, 54, 46, 34))
    for points, widths in (([(165, 215), (110, 172), (62, 140)], (28, 18, 9)), ([(165, 190), (226, 150), (276, 120)], (28, 18, 9)), ([(160, 372), (108, 384)], (40, 12)), ([(170, 372), (226, 384)], (40, 12))):
        branch(points, widths)
    # A door between the roots.
    door = ((np.abs(xs - 163) < 11) & (ys > 345)) | (np.hypot(xs - 163, ys - 346) < 11)
    d.fill(((np.abs(xs - 163) < 14) & (ys > 345)) | (np.hypot(xs - 163, ys - 346) < 14), rgb("#a68258"))
    d.fill(door, surface("boards", 330, 380, ramp(WOOD), random))
    d.fill(d.area(170, 362, 2, 2), rgb("#ffd24c"))
    for x, y in ((158, 312), (170, 262)):
        r = np.hypot(xs - x, ys - y)
        d.fill(r < 8, rgb("#3d2a26"))
        d.fill(r < 6, rgb("#ffe08a"))
        d.fill((r < 6) & ((np.abs(xs - x) < 1) | (np.abs(ys - y) < 1)), rgb("#5a4032"))
        d.lights.append((x, y, "#ffd98a", 4))
    # The platform with a small house.
    d.beam(62, 232, 206, 6, bark)
    for x in range(64, 266, 12):
        d.beam(x, 220, 2, 12, bark)
    d.beam(62, 219, 206, 2, bark)
    for a, b in ((92, 142), (236, 188)):
        for t in np.linspace(0, 1, 60):
            d.fill(d.area(int(a + (b - a) * t), int(238 + 34 * t), 4, 3), colors[2])
    for x in (84, 246):
        d.put(lantern(random, "#c8f08a"), x, 250)
        d.lights.append((x, 246, "#c8f08a", 5))
    for x, y, w, h in ((60, 120, 130, 74), (268, 104, 126, 72), (120, 78, 140, 78), (214, 66, 140, 78), (166, 44, 130, 70), (165, 118, 100, 48), (36, 148, 70, 40), (296, 138, 66, 40)):
        d.put(leaves(random, w, h), x, y + 38)
    return d
