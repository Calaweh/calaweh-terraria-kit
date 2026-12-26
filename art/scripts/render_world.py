"""Draws a stored world with the mod's own pictures, to judge the island without opening the game.

usage: render_world.py TILES_FILE NAMES_FILE ART_FOLDER OUTPUT.png [LEFT TOP WIDTH HEIGHT] [--bright]
Vanilla plants and trees are only rough shapes here. Light is only similar to the game's.
"""
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from export import COLUMNS, PHASES, ROWS, block_sheet, frames
from materials import rgb

B = 8
CORAL, MOSS, BLUE, VIOLET = (np.array(c) for c in ((.85, .55, .75), (.22, .85, .7), (.4, .95, 1.2), (.75, .5, 1.1)))
LIGHTS = {"FanCoral": CORAL * .5, "TubeCoral": CORAL, "BrainCoral": CORAL * .4, "Anemone": CORAL * .7, "SmallMushroom": MOSS * .6, "Mushroom": MOSS, "GiantMushroom": MOSS * 1.3, "Crystals": BLUE, "HangingCrystals": VIOLET,
          "Column": BLUE * .3, "BrokenColumn": BLUE * .3, "TempleGate": BLUE * .6, "GiantClam": (.9, 1.2, 1.3), "Lantern": BLUE, "LongLantern": BLUE}
GLOW = {"JadeBlock": (.09, .36, .3), "ReefBlock": (.48, .24, .36), "AbyssBlock": (.07, .24, .38)}
FLAT = {"PalmWood": "#b07a48", "WoodenBeam": "#6b4a30", "VineRope": "#3f8a3c", "Trees": "#6b4632", "PalmTree": "#a67442", "Plants": "#58b64c", "Containers": "#4fb0d8", "Bubble": "#a8e4ff", "Gold": "#e0b83c", "Silver": "#b8c4cc", "Iron": "#a07860"}


def half(path):
    picture = Image.open(path).convert("RGBA")
    return np.array(picture.resize((picture.width // 2, picture.height // 2), Image.NEAREST))


def paste(image, picture, left, top):
    height, width = picture.shape[:2]
    if left < 0 or top < 0 or top + height > image.shape[0] or left + width > image.shape[1]:
        return
    visible = picture[..., 3] > 100
    image[top:top + height, left:left + width][visible] = picture[..., :3][visible]


def main():
    arguments = [a for a in sys.argv[1:] if a != "--bright"]
    raw = np.fromfile(arguments[0], np.uint8)
    width, height = np.frombuffer(raw[:16].tobytes(), np.int32)[:2]
    tiles = np.frombuffer(raw[16:].tobytes(), np.int16).reshape(height, width, 5)
    names, solid_types, walls = {-1: ""}, set(), {}
    for line in open(arguments[1]):
        group, number, solid, name = line.split()
        if group == "T":
            names[int(number)] = name
            if solid == "1":
                solid_types.add(int(number))
        else:
            walls[int(number)] = name
    art = arguments[2]
    x0, y0, w, h = map(int, arguments[4:8]) if len(arguments) > 7 else (0, 0, width, height)
    kind, wall, frame_x, frame_y, liquid = (tiles[..., i] for i in range(5))
    solid = np.isin(kind, list(solid_types))

    pictures = {}
    vanilla_rock = {"Dirt": block_sheet("dirt", 2)[..., :], "Sand": block_sheet("sand", 3), "HardenedSand": None}
    vanilla_rock["Grass"] = vanilla_rock["Dirt"]
    vanilla_rock["HardenedSand"] = vanilla_rock["Sand"]
    by_shape = {}
    for place, (sides, corners) in frames().items():
        if not corners:
            by_shape.setdefault("".join(s for s in "udlr" if s in sides), place)
    wall_colors = {"DirtUnsafe": "#33211b", "HardenedSand": "#5c472c"}

    surface = np.where(solid.any(0), solid.argmax(0), height)
    image = np.zeros((h * B, w * B, 3))
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            top, left = (y - y0) * B, (x - x0) * B
            cell = image[top:top + B, left:left + B]
            name = walls.get(wall[y, x], "")
            if name.endswith("Wall") and name[:-4] + "Block" in ("JadeBlock", "ReefBlock", "AbyssBlock", "TempleBlock"):
                if name not in pictures:
                    pictures[name] = half(f"{art}/{name}.png")
                cell[:] = pictures[name][y % PHASES * B:y % PHASES * B + B, x % PHASES * B:x % PHASES * B + B, :3]
            elif wall[y, x] > 0:
                cell[:] = rgb(wall_colors.get(name, "#303030"))
            else:
                cell[:] = rgb("#4f8fdc") + (rgb("#bfe9f5") - rgb("#4f8fdc")) * min(1, max(0, (y - 150) / 90))
            here = kind[y, x]
            if here < 0:
                continue
            name = names[here]
            shape = None
            if name in vanilla_rock:
                sides = "".join(s for s, dy, dx in (("u", -1, 0), ("d", 1, 0), ("l", 0, -1), ("r", 0, 1)) if not solid[y + dy, x + dx]) if 0 < x < width - 1 and 0 < y < height - 1 else ""
                column, row = by_shape[sides]
                sheet = vanilla_rock[name]
                shape = (y % PHASES * ROWS + row) * 9, (x % PHASES * COLUMNS + column) * 9
            elif name.startswith("Gear"):
                continue
            elif os.path.exists(f"{art}/{name}.png"):
                if name not in pictures:
                    pictures[name] = half(f"{art}/{name}.png")
                sheet = pictures[name]
                shape = frame_y[y, x] // 2, frame_x[y, x] // 2
                if name.endswith("Block"):
                    shape = shape[0] + y % PHASES * ROWS * 9, shape[1] + x % PHASES * COLUMNS * 9
            elif name == "BoatTile":
                if name not in pictures:
                    pictures[name] = half(os.path.join(art, "../../Boats/BoatTile.png"))
                sheet, shape = pictures[name], (frame_y[y, x] // 2, frame_x[y, x] // 2)
            if shape:
                part = sheet[shape[0]:shape[0] + B, shape[1]:shape[1] + B]
                if part.shape[:2] != (B, B):
                    raise ValueError(f"{name} at {x},{y} has a frame outside its picture: {frame_x[y, x]}, {frame_y[y, x]}")
                visible = part[..., 3] > 100
                cell[visible] = part[..., :3][visible]
            else:
                margin = {"Trees": 2, "PalmTree": 2, "VineRope": 3, "WoodenBeam": 2, "Plants": 2}.get(name, 0)
                cell[(4 if name == "Plants" else 0):, margin:B - margin] = rgb(FLAT.get(name, "#ff00ff"))

    machine_art = os.path.join(art, "../../Machines/Art")
    for y, x in np.argwhere(np.isin(kind, [n for n, name in names.items() if name.startswith("Gear")])):
        size = frame_x[y, x] // 54
        if frame_x[y, x] % 54 != 18 or frame_y[y, x] != 18:
            continue  # Only the middle of a gear draws it.
        middle = (x - x0) * B + B // 2, (y - y0) * B + B // 2
        if names[kind[y, x]] == "GearWinch":
            lift = half(f"{machine_art}/Elevator.png")  # Its place next to the winch, as in SunkenTemple.cs.
            paste(image, lift[:lift.shape[0] // 2], middle[0] - int(5.5 * B) - 22, middle[1] + 6 * B + B // 2 - 14)
        if size:
            sheet = half(f"{machine_art}/{['', 'GearSmall', 'GearMedium', 'GearLarge'][size]}.png")
            paste(image, sheet[:sheet.shape[1]], middle[0] - sheet.shape[1] // 2, middle[1] - sheet.shape[1] // 2)
        hub = half(f"{machine_art}/GearHubs.png")
        paste(image, hub[:, 18:36] if names[kind[y, x]] != "GearAxle" else hub[:, :18], middle[0] - 9, middle[1] - 9)

    # Water and light.
    sub = np.s_[y0:y0 + h, x0:x0 + w]
    wet = np.kron((liquid[sub] > 0) & ~solid[sub], np.ones((B, B), bool))
    image[wet] = image[wet] * 0.66 + rgb("#2468b8") * 0.34
    if "--bright" not in sys.argv:
        light = np.zeros((h + 40, w + 40, 3))
        ys, xs = np.arange(y0 - 20, y0 + h + 20).clip(0, height - 1), np.arange(x0 - 20, x0 + w + 20).clip(0, width - 1)
        area_kind, area_solid, area_wall, area_liquid = (a[np.ix_(ys, xs)] for a in (kind, solid, wall, liquid))
        light[(area_wall == 0) & ~area_solid] = 1
        for number, name in names.items():
            if name in LIGHTS:
                light[area_kind == number] = LIGHTS[name]
            if name in GLOW:
                open_above = np.vstack([np.zeros((1, w + 40), bool), ~area_solid[:-1]])
                light[(area_kind == number) & open_above] = GLOW[name]
        keep = np.where(area_solid[..., None], 0.8, np.where((area_liquid > 0)[..., None], np.array([0.88, 0.92, 0.95]), 0.91))
        for _ in range(26):
            p = np.pad(light, ((1, 1), (1, 1), (0, 0)))
            light = np.maximum(light, np.maximum.reduce([p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]]) * keep)
        light = light[20:-20, 20:-20]
        light = np.minimum(light, 1)
        image *= np.dstack([np.array(Image.fromarray(light[..., i].astype(np.float32)).resize((w * B, h * B), Image.BILINEAR)) for i in range(3)])
    Image.fromarray(image.clip(0, 255).astype(np.uint8)).save(arguments[3])


if __name__ == "__main__":
    main()
