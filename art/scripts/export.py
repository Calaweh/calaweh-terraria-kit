"""Writes the pictures of the island for the mod: blocks, walls, decorations and small sea animals.

usage: export.py WORLDTRAVEL_FOLDER
"""
import os
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import decorations as deco
import grove
import temple
from materials import BLOCK, COATS, MATERIALS, PATTERN, noise, rgb, texture

PHASES = PATTERN // BLOCK  # The rock repeats after this many blocks.
COLUMNS, ROWS = 13, 5  # The part of the game's own frame layout that is needed.
ROCKS = {"Jade": "jade", "Reef": "reef", "Abyss": "abyss", "Temple": "brick"}

CORALS = [["#7a2450", "#c94f7c", "#ff8f94", "#ffe0c2"], ["#4a2a86", "#7d4fc4", "#b98af0", "#f0d8ff"], ["#8a4a1e", "#dd8436", "#ffc062", "#fff0b0"], ["#135a78", "#249bb0", "#62dccb", "#d8fff0"]]
MOSS, CYAN = ["#0d5a55", "#14918a", "#4be0bd", "#e0ffe6"], ["#16407c", "#2a86c4", "#6fe0f0", "#f0ffff"]
KELP = ["#174d3a", "#2b7a4b", "#66b85c", "#b5e07a"]
BEACH_GRASS = ["#6b7a33", "#8fa044", "#b9c45a", "#dfe08a"]
JADE_STONE, REEF_STONE = ["#254549", "#355f60", "#74a698", "#a2f7d2"], ["#54305c", "#7a4678", "#d08fae", "#ffc9b8"]


def frames():
    """(column, row) in the game's layout -> open sides (u, d, l, r) and open corners (ul, ur, dl, dr)."""
    result = {}

    def add(places, sides="", corners=""):
        for place in places:
            result[place] = (set(sides), set(corners.split()))

    add([(1, 1), (2, 1), (3, 1)])
    add([(6, 1), (7, 1), (8, 1)], "", "ul ur")
    add([(6, 2), (7, 2), (8, 2)], "", "dl dr")
    add([(10, 0), (10, 1), (10, 2)], "", "ul dl")
    add([(11, 0), (11, 1), (11, 2)], "", "ur dr")
    add([(1, 0), (2, 0), (3, 0)], "u")
    add([(1, 2), (2, 2), (3, 2)], "d")
    add([(0, 0), (0, 1), (0, 2)], "l")
    add([(4, 0), (4, 1), (4, 2)], "r")
    add([(0, 3), (2, 3), (4, 3)], "ul")
    add([(1, 3), (3, 3), (5, 3)], "ur")
    add([(0, 4), (2, 4), (4, 4)], "dl")
    add([(1, 4), (3, 4), (5, 4)], "dr")
    add([(5, 0), (5, 1), (5, 2)], "lr")
    add([(6, 4), (7, 4), (8, 4)], "ud")
    add([(6, 0), (7, 0), (8, 0)], "ulr")
    add([(6, 3), (7, 3), (8, 3)], "dlr")
    add([(9, 0), (9, 1), (9, 2)], "udl")
    add([(12, 0), (12, 1), (12, 2)], "udr")
    add([(9, 3), (10, 3), (11, 3)], "udlr")
    return result


def block_sheet(name, seed=1):
    """All frames of a block for every phase of the rock pattern, in picture pixels with a gap of one."""
    step = BLOCK + 1
    sheet = np.zeros((PHASES * ROWS * step, PHASES * COLUMNS * step, 4), np.uint8)
    rough = np.random.default_rng(seed + 5).random((PATTERN, PATTERN))
    lengths = (2 + 4.5 * noise(PATTERN, 4, seed + 40)[0] + 1.5 * (rough[0] > 0.6)).astype(int)
    inside = texture(name, seed)
    shades = [rgb(c) for c in MATERIALS[name]["shades"]]
    coat = [rgb(c) for c in COATS[name]] if name in COATS else None
    drawn = {}
    for (column, row), (sides, corners) in frames().items():
        key = (tuple(sorted(sides)), tuple(sorted(corners)))
        if key not in drawn:
            drawn[key] = paint_shape(sides, corners, inside, rough, lengths, shades, coat)
        plane = drawn[key]
        for py in range(PHASES):
            for px in range(PHASES):
                top, left = (py * ROWS + row) * step, (px * COLUMNS + column) * step
                sheet[top:top + BLOCK, left:left + BLOCK] = plane[py * BLOCK:(py + 1) * BLOCK, px * BLOCK:(px + 1) * BLOCK]
    return sheet


def paint_shape(sides, corners, inside, rough, lengths, shades, coat):
    """The same shape at every place of the pattern at once: a plane where each block stands alone."""
    around = np.ones((3 * BLOCK, 3 * BLOCK), bool)
    b = BLOCK
    if "u" in sides: around[:b] = False
    if "d" in sides: around[2 * b:] = False
    if "l" in sides: around[:, :b] = False
    if "r" in sides: around[:, 2 * b:] = False
    for corner in corners:
        ys = slice(0, b) if corner[0] == "u" else slice(2 * b, None)
        xs = slice(0, b) if corner[1] == "l" else slice(2 * b, None)
        around[ys, xs] = False
    # One 24 x 24 picture for each phase, all at the same time.
    n = PHASES * PHASES
    solid = np.repeat(around[None], n, 0)
    index = np.arange(-b, 2 * b)
    phase_y, phase_x = np.divmod(np.arange(n), PHASES)
    ys = (phase_y[:, None] * b + index) % PATTERN
    xs = (phase_x[:, None] * b + index) % PATTERN
    grain = rough[ys[:, :, None], xs[:, None, :]]
    pad = np.pad(solid, ((0, 0), (1, 1), (1, 1)), mode="edge")
    count = sum(pad[:, 1 + i:1 + i + 3 * b, 1 + j:1 + j + 3 * b].astype(int) for i in (-1, 0, 1) for j in (-1, 0, 1)) - 1
    solid &= ~((count <= 3) | ((count <= 5) & (grain < 0.22)))
    depth, from_top = np.full(solid.shape, 9), np.full(solid.shape, 99)
    rest, column = solid.copy(), solid.copy()
    for i in range(9):
        p = np.pad(rest, ((0, 0), (1, 1), (1, 1)), mode="edge")
        inner = rest & p[:, :-2, 1:-1] & p[:, 2:, 1:-1] & p[:, 1:-1, :-2] & p[:, 1:-1, 2:]
        depth[rest & ~inner] = i
        rest = inner
        upper = column & np.concatenate([column[:, :1], column[:, :-1]], 1)
        from_top[column & ~upper] = i
        column = upper
    color = inside[ys[:, :, None], xs[:, None, :]] * np.clip(1.08 - depth * 0.025, 0.86, 1.1)[..., None]
    color[depth == 1] = color[depth == 1] * 0.35 + shades[3] * 0.65
    color[from_top == 1] = shades[4]
    color[depth == 0] = shades[0]
    if coat:
        length = np.broadcast_to(lengths[xs][:, None, :], solid.shape)
        for i, tone in enumerate((2, 3, 2, 1, 1, 0, 0, 0)):
            color[(from_top == i) & (i < length)] = coat[tone]
    result = np.dstack([color.clip(0, 255).reshape(-1, 3 * b, 3), (solid * 255).reshape(-1, 3 * b, 1)]).reshape(n, 3 * b, 3 * b, 4)
    middle = result[:, b:2 * b, b:2 * b].astype(np.uint8)
    return middle.reshape(PHASES, PHASES, b, b, 4).swapaxes(1, 2).reshape(PATTERN, PATTERN, 4)


def wall_texture(name, seed=50):
    inside = texture(name, seed)
    mean = inside.mean((0, 1))
    return np.dstack([((inside - mean) * 0.6 + mean) * 0.5, np.full(inside.shape[:2], 255)]).astype(np.uint8)


def skip(random, count, left):
    """Leaves out the numbers that pictures now in grove.py used to take, so that the later pictures stay the same."""
    random.bit_generator.advance(count)
    random.bit_generator.state = {**random.bit_generator.state, "has_uint32": 1, "uinteger": left}
    return []


def decoration_pictures():
    """name -> (width, height in blocks, hanging, pictures)."""
    r, new = np.random.default_rng(12), grove.pictures()
    many = range(4)
    flip = Image.FLIP_TOP_BOTTOM
    return {
        "FanCoral": (5, 4, False, [deco.fan_coral(r, CORALS[i]) for i in many]),
        "TubeCoral": (4, 4, False, [deco.tube_coral(r, CORALS[i]) for i in many]),
        "BrainCoral": (3, 2, False, [deco.brain_coral(r, CORALS[i]) for i in many]),
        "Anemone": (3, 3, False, [deco.anemone(r, CORALS[i]) for i in many]),
        "Kelp": (2, 4, False, [deco.kelp(r, KELP, 32) for _ in many]),
        "TallKelp": (2, 7, False, [deco.kelp(r, KELP, 56) for _ in many]),
        "SmallMushroom": (2, 1, False, new["SmallMushroom"]),
        "Mushroom": (3, 3, False, new["Mushroom"]),
        "GiantMushroom": (5, 6, False, new["GiantMushroom"]),
        "MossTuft": (1, 1, False, new["MossTuft"] + skip(r, 154, 3052476906)),
        "BeachGrass": (1, 1, False, [deco.small_tuft(r, BEACH_GRASS) for _ in many]),
        "Shells": (2, 1, False, [deco.shell_pile(r) for _ in many]),
        "Starfish": (1, 1, False, [deco.starfish(r) for _ in range(2)]),
        "Crystals": (4, 4, False, [deco.crystals(r, CYAN, s) for s in (0.75, 0.9, 0.98)]),
        "StoneArch": (10, 10, False, new["StoneArch"] + skip(r, 177, 1384471781)),
        "Column": (3, 18, False, [deco.column(r, 143) for _ in range(2)]),
        "BrokenColumn": (3, 11, False, [deco.column(r, 87, True) for _ in range(2)]),
        "TempleGate": (10, 12, False, [temple.gate(np.random.default_rng(5), False), temple.gate(np.random.default_rng(6), True)]),
        "GiantClam": (12, 8, False, [temple.giant_clam(np.random.default_rng(5))]),
        "Stalactite": (2, 3, True, [deco.stalactite(r, JADE_STONE, h) for h in (14, 19, 22)] + [deco.stalactite(r, REEF_STONE, h) for h in (14, 19, 22)]),
        "HangingCrystals": (3, 3, True, [deco.crystals(r, CORALS[1], s).transpose(flip) for s in (0.6, 0.7, 0.72)]),
        "Vine": (2, 3, True, [deco.vine(r, MOSS, h, f) for h, f in ((16, None), (23, None), (23, "#ffd27a"))]),
        "LongVine": (2, 6, True, [deco.vine(r, MOSS, h, f) for h, f in ((38, None), (46, None), (46, "#ffd27a"))]),
        "Lantern": (3, 6, True, [deco.lantern(r, 29)]),
        "LongLantern": (3, 9, True, [deco.lantern(r, 53)]),
    }


def decoration_sheet(width, height, hanging, pictures):
    """Puts every picture in its own field and cuts it into blocks with a gap."""
    step = BLOCK + 1
    sheet = Image.new("RGBA", (len(pictures) * width * step, height * step))
    for n, picture in enumerate(pictures):
        box = picture.getbbox()
        picture = picture.crop((box[0], 0, box[2], picture.height))
        if picture.width > width * BLOCK or picture.height > height * BLOCK:
            extra_x, extra_y = picture.width - width * BLOCK, picture.height - height * BLOCK
            if max(extra_x, extra_y) > 3:
                raise ValueError(f"picture {n} of {width} x {height} is too big: {picture.size}")
            left, top = max(0, extra_x) // 2, max(0, extra_y) if not hanging else 0
            picture = picture.crop((left, top, left + min(picture.width, width * BLOCK), top + min(picture.height, height * BLOCK)))
        field = Image.new("RGBA", (width * BLOCK, height * BLOCK))
        field.paste(picture, ((field.width - picture.width) // 2, 0 if hanging else field.height - picture.height))
        for x in range(width):
            for y in range(height):
                sheet.paste(field.crop((x * BLOCK, y * BLOCK, (x + 1) * BLOCK, (y + 1) * BLOCK)), ((n * width + x) * step, y * step))
    return sheet


def strip(pictures, width, height):
    sheet = Image.new("RGBA", (width * len(pictures), height))
    for n, picture in enumerate(pictures):
        sheet.paste(picture, (n * width + (width - picture.width) // 2, (height - picture.height) // 2))
    return sheet


def buried_pictures():
    """Finds inside the rock, two blocks wide and high: fossils first, then gems for jade, reef and abyss."""
    r = np.random.default_rng(4)
    fossils = [deco.fossil(np.random.default_rng(s)) for s in range(4)]
    return [p.crop(p.getbbox()) for p in fossils] + [deco.gems(r, c) for c in (MOSS, CORALS[0], CORALS[2], CYAN)]


def save(picture, path):
    if isinstance(picture, np.ndarray):
        picture = Image.fromarray(picture)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    picture.resize((picture.width * 2, picture.height * 2), Image.NEAREST).save(path, optimize=True)


def main():
    folder = os.path.join(sys.argv[1], "Island/Art")
    with ProcessPoolExecutor(4) as pool:
        sheets = list(pool.map(block_sheet, ROCKS.values()))
    for (name, material), sheet in zip(ROCKS.items(), sheets):
        save(sheet, f"{folder}/{name}Block.png")
        save(sheet[9:17, 2 * 9:2 * 9 + 8] if material == "brick" else sheet[27:35, 0:8], f"{folder}/{name}Item.png")
        save(wall_texture(material), f"{folder}/{name}Wall.png")
    for name, (width, height, hanging, pictures) in decoration_pictures().items():
        save(decoration_sheet(width, height, hanging, pictures), f"{folder}/{name}.png")
        print(f"{name} {width} {height} {len(pictures)} {'hanging' if hanging else 'standing'}")
    save(strip(buried_pictures(), 16, 16), f"{folder}/Buried.png")
    r = np.random.default_rng(3)
    save(strip([deco.jellyfish(r, c) for c in (CORALS[1], CORALS[0], CYAN)], 16, 24), f"{folder}/Jellyfish.png")
    fish = [deco.fish(np.random.default_rng(1), c) for c in CORALS]
    save(strip([f if np.array(f)[3, 10, 3] else f.transpose(Image.FLIP_LEFT_RIGHT) for f in fish], 12, 8), f"{folder}/Fish.png")


if __name__ == "__main__":
    main()
