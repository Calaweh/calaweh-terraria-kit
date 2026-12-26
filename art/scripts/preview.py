"""Draws a cross-section of the island as it is planned, to judge colours and detail before anything is built in the game.

usage: preview.py OUTPUT.png
"""
import math
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import decorations as deco
import grove
import temple
from materials import BLOCK, COATS, noise, paint_blocks, paint_walls, rgb

WIDTH, HEIGHT, SEA = 160, 92, 24
NAMES = ["sand", "dirt", "jade", "reef", "abyss", "brick"]
SAND, DIRT, JADE, REEF, ABYSS, BRICK = range(6)

CORALS = [["#7a2450", "#c94f7c", "#ff8f94", "#ffe0c2"], ["#4a2a86", "#7d4fc4", "#b98af0", "#f0d8ff"], ["#8a4a1e", "#dd8436", "#ffc062", "#fff0b0"], ["#135a78", "#249bb0", "#62dccb", "#d8fff0"]]
MOSS, CYAN = ["#0d5a55", "#14918a", "#4be0bd", "#e0ffe6"], ["#16407c", "#2a86c4", "#6fe0f0", "#f0ffff"]
KELP = ["#174d3a", "#2b7a4b", "#66b85c", "#b5e07a"]

random = np.random.default_rng(12)


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def build_map():
    x = np.arange(WIDTH)
    ground = np.where(x < 48, 47 - 21 * smooth(x / 50) ** 1.3, 25.5 - np.clip(x - 48, 0, 26) * 0.1 - 8 * smooth((x - 74) / 22) - 2.2 * np.sin(x / 9.0) * smooth((x - 74) / 20) + 5 * smooth((x - 132) / 26))
    ground = ground.round().astype(int)
    ys, xs = np.mgrid[0:HEIGHT, 0:WIDTH]
    n = np.tile(noise(96, 8, 3), (2, 2))[:HEIGHT, :WIDTH] - 0.5
    fine = np.tile(noise(96, 4, 5), (2, 2))[:HEIGHT, :WIDTH] - 0.5
    depth = ys - ground[None, :]

    kind = np.where(ys + n * 12 > 58 + 6 * smooth((92 - xs) / 30), ABYSS, JADE)
    kind = np.where((xs + n * 22 < 88) & (ys + n * 14 > 44), REEF, kind)
    kind = np.where((xs + n * 26 < 60) & (ys + n * 12 > 76), ABYSS, kind)
    kind = np.where(depth < 7 + n * 8, np.where(xs + n * 8 < 74, SAND, DIRT), kind)
    walls = kind.copy()
    kind = np.where(depth < 0, -1, kind)

    def dig(cx, cy, rx, ry, rough=0.75):
        kind[((xs - cx) / rx) ** 2 + ((ys - cy) / ry) ** 2 < 1 + (n * 1.1 + fine * 0.7) * rough] = -1

    def tunnel(points, radius):
        for (ax, ay), (bx, by) in zip(points, points[1:]):
            steps = int(max(abs(bx - ax), abs(by - ay))) + 1
            for t in np.linspace(0, 1, steps):
                dig(ax + (bx - ax) * t, ay + (by - ay) * t, radius, radius, 0.5)

    for cave in ((104, 39, 19, 6.5), (124, 43, 13, 6), (87, 41, 8, 4)):
        dig(*cave)
    for cave in ((41, 62, 24, 8.5), (66, 67, 14, 6.5), (20, 60, 13, 7)):
        dig(*cave)
    tunnel([(128, 14), (124, 24), (117, 33)], 2.3)
    tunnel([(9, 43), (13, 52), (20, 60)], 3)
    tunnel([(78, 69), (88, 74), (98, 76)], 2.6)
    tunnel([(128, 46), (134, 56), (128, 66)], 2.3)

    # Ledges and pillars, so that no cave is one empty bubble.
    def fill(cx, cy, rx, ry, what):
        here = ((xs - cx) / rx) ** 2 + ((ys - cy) / ry) ** 2 < 1 + n * 1.3 + fine
        kind[here & (kind < 0)] = what

    for x, y, rx, ry in ((96, 38.5, 4.5, 1.3), (109, 36, 3.5, 1.2), (119, 41.5, 3.2, 1.2)):
        fill(x, y, rx, ry, JADE)
    for x, y, rx, ry in ((29, 61.5, 4, 1.4), (45, 58.5, 4.5, 1.3), (62, 64, 3.5, 1.2)):
        fill(x, y, rx, ry, REEF)
    fill(53, 62, 2.2, 14, REEF)

    # The sleeping temple: a hall with a stepped floor and walls of its own.
    kind[63:88, 94:148] = np.where((fine[63:88, 94:148] > -0.36), BRICK, ABYSS)
    walls[63:88, 94:148] = BRICK
    kind[66:84, 97:145] = -1
    for i in range(4):
        kind[83 - i, 110 + i * 2:132 - i * 2] = BRICK
    dig(97, 76, 5, 3.5)
    dig(127, 65, 5, 3.5)
    dig(141, 67, 5, 3)
    return kind, walls, ground, depth


def main():
    kind, walls, ground, depth = build_map()
    size = (HEIGHT * BLOCK, WIDTH * BLOCK)
    py, px = np.mgrid[0:size[0], 0:size[1]]

    # Sky with a sun, clouds and two far islands.
    t = np.clip(py / (SEA * BLOCK), 0, 1)[..., None]
    sky = rgb("#3f7fd8") * (1 - t) + rgb("#bfe9f5") * t
    glow = np.exp(-np.hypot(px - 250, py - 58) / 60)[..., None]
    sky = sky * (1 - glow * 0.7) + rgb("#fff3c4") * glow * 0.7
    layer = Image.fromarray(sky.clip(0, 255).astype(np.uint8)).convert("RGBA")
    for x, y, w, h in ((40, 26, 110, 40), (330, 8, 150, 46), (520, 60, 80, 26), (700, 6, 120, 38), (930, 10, 90, 28), (1130, 0, 130, 34)):
        layer.alpha_composite(deco.cloud(random, w, h), (x, y))
    sky = np.array(layer)[..., :3].astype(float)
    for base, height, scale, tone in ((SEA * BLOCK, 38, 90, "#8fbfd6"), (SEA * BLOCK, 24, 45, "#6ba6bd")):
        ridge = base - height * (0.5 + 0.5 * np.sin(px / scale + height)) * (0.6 + 0.4 * np.sin(px / (scale * 0.37)))
        sky[(py > ridge)] = rgb(tone)
    image = sky

    underground = np.kron(depth > 0, np.ones((BLOCK, BLOCK), bool))
    wall = paint_walls(walls, NAMES)
    image[underground] = wall[underground]

    # Large pale shapes on the walls make the caves feel deep.
    scenery = Image.fromarray(np.dstack([image, np.full(size, 255)]).clip(0, 255).astype(np.uint8))
    lights = []

    def put(picture, x, floor, front=1.0, hang=False):
        """x and floor in blocks; `front` below 1 fades it into the background."""
        if front < 1:
            pixels = np.array(picture).astype(float)
            pixels[..., :3] *= front
            picture = Image.fromarray(pixels.astype(np.uint8))
        left, top = int(x * BLOCK + 4 - picture.width / 2), int(floor * BLOCK - (0 if hang else picture.height)) + (0 if hang else 1)
        layer = Image.new("RGBA", scenery.size)
        layer.paste(picture, (left, top))
        scenery.alpha_composite(layer)

    open_ = kind < 0
    floors = [(x, y) for x in range(2, WIDTH - 2) for y in range(4, HEIGHT - 3) if open_[y - 1, x] and open_[y - 2, x] and not open_[y, x]]
    roofs = [(x, y) for x in range(2, WIDTH - 2) for y in range(4, HEIGHT - 3) if open_[y, x] and open_[y + 1, x] and not open_[y - 1, x]]
    zone = lambda x, y: "hall" if 96 < x < 146 and y > 64 else "reef" if x < 90 and y > 48 else "moss" if depth[y, x] > 6 else "seabed" if x < 47 else "beach" if x < 74 else "hill"

    for x in (113.5, 130.5):
        put(temple.arch(random), x, 84, 0.62)
        lights.append((x, 77, "#3fb4d0", 6))
    for x in (102, 109, 135, 142):
        put(deco.column(random, 142, False), x, 84, 0.42)
    for x, y in floors:
        z = zone(x, y)
        if z == "reef" and random.random() < 0.3:
            put(deco.fan_coral(random, CORALS[random.integers(0, 4)]), x, y + 1, 0.4)
        if z == "moss" and random.random() < 0.22:
            put(grove.mushroom(random, int(random.integers(4))), x, y + 1, 0.4)

    # Big things first, small things in front of them.
    trees = [79, 87.5, 96, 106, 137, 146, 154]
    for x in trees:
        put(deco.tree(random), x, ground[int(x)] + 0.4)
    put(grove.stone_arch(random), 117.5, ground[118] + 1.2)
    for x, tall in ((52, 52), (56.5, 66), (63, 58), (70, 48)):
        put(deco.palm(random, tall), x, ground[int(x)] + 0.3)

    put(temple.giant_clam(random), 121, 80.2)
    lights.append((121, 76, "#8ff4ff", 15))
    for x, tall, broken in ((99.5, 146, False), (106, 90, True), (137, 146, False), (143.5, 146, False)):
        put(deco.column(random, tall, broken), x, 84)
        lights.append((x, 76, "#3fc8d8", 4))

    last = {}

    def free(name, x, gap):
        if x - last.get(name, -99) < gap:
            return False
        last[name] = x
        return True

    for x, y in floors:
        z, r = zone(x, y), random.random()
        if z in ("reef", "seabed"):
            shades = CORALS[random.integers(0, 4)]
            if r < 0.17 and free(("a", y // 8), x, 4):
                put(deco.fan_coral(random, shades), x, y + 0.2)
            elif r < 0.36 and free(("b", y // 8), x, 3):
                put(deco.tube_coral(random, shades), x, y + 0.2)
                lights.append((x, y - 2, shades[2], 5 if z == "reef" else 2))
            elif r < 0.5:
                put(deco.brain_coral(random, shades), x, y + 0.2)
            elif r < 0.64:
                put(deco.anemone(random, shades), x, y + 0.2)
                lights.append((x, y - 1, shades[3], 3.5))
            elif r < 0.8 and z == "seabed" or r < 0.7:
                put(deco.kelp(random, KELP, int(random.integers(26, 58))), x, y + 0.2)
        elif z == "moss":
            if r < 0.2 and free("m", x, 3):
                tall = int(random.integers(12, 27))
                put(grove.giant_mushroom(random, int(random.integers(4))), x, y + 0.2)
                lights.append((x, y - tall / 10, "#4be0bd", 6))
            elif r < 0.4:
                put(grove.small_mushroom(random, int(random.integers(4))), x, y + 0.2)
                lights.append((x, y - 1, "#4be0bd", 3))
            elif r < 0.75:
                put(deco.grass_tuft(random, COATS["jade"]), x, y + 0.2)
        elif z == "hall":
            if r < 0.14 and free("c", x, 5) and not 108 < x < 134:
                put(deco.crystals(random, CYAN, random.uniform(0.6, 1.05)), x, y + 0.2)
                lights.append((x, y - 2, "#5fe0ff", 8))
            elif r < 0.3 and not 112 < x < 130:
                put(deco.anemone(random, CORALS[1]), x, y + 0.2)
        elif z == "beach":
            if r < 0.14:
                put(deco.shell_pile(random), x, y + 0.2)
            elif r < 0.24:
                put(deco.starfish(random), x, y + 0.2)
            elif r < 0.34:
                put(deco.grass_tuft(random, ["#6b7a33", "#8fa044", "#b9c45a", "#dfe08a"]), x, y + 0.2)
        elif z == "hill" and r < 0.85:
            put(deco.grass_tuft(random, COATS["dirt"]), x, y + 0.2)

    for x, y in roofs:
        z, r = zone(x, y), random.random()
        if z == "moss" and r < 0.42:
            put(deco.vine(random, MOSS, int(random.integers(10, 38)), "#ffd27a" if r < 0.13 else None), x, y, hang=True)
            if r < 0.13:
                lights.append((x, y + 2, "#ffcf7a", 4))
        elif z in ("moss", "reef") and r < 0.62 and free("st" + z, x, 2):
            put(deco.stalactite(random, ["#254549", "#355f60", "#74a698", "#a2f7d2"] if z == "moss" else ["#54305c", "#7a4678", "#d08fae", "#ffc9b8"], int(random.integers(8, 26))), x, y - 0.2, hang=True)
        elif z == "reef" and r < 0.8 and free("rc", x, 4):
            put(deco.crystals(random, CORALS[1], 0.7).transpose(Image.FLIP_TOP_BOTTOM), x, y, hang=True)
            lights.append((x, y + 1, "#c08aff", 5))
        elif z == "hall" and r < 0.2:
            put(deco.vine(random, CYAN, int(random.integers(12, 40))), x, y, hang=True)

    for x, chain in ((105, 30), (115.5, 52), (128.5, 52), (138.5, 30)):
        put(deco.lantern(random, chain), x, 66, hang=True)
        lights.append((x, 66 + chain / 8 + 1.5, "#9ff4ff", 6))
    put(temple.guardian(random), 111, 82.2)
    put(temple.guardian(random, True), 132, 82.2)

    for x, y in ((30, 57), (59, 60), (39, 64), (70, 65), (17, 58)):
        put(deco.jellyfish(random, CORALS[1] if x < 90 else CYAN), x, y)
        lights.append((x, y - 1.5, "#d9a8ff" if x < 90 else "#9ff4ff", 4.5))
    for _ in range(26):
        x, y = random.integers(4, 78), random.integers(28, 70)
        if open_[y, x] and open_[y, x + 1] and (depth[y, x] > 6 or depth[y, x] < -1 and x < 44):
            put(deco.fish(random, CORALS[random.integers(0, 4)]), x, y)

    image = np.array(scenery)[..., :3].astype(float)
    blocks, solid = paint_blocks(kind, NAMES)
    behind = solid & (np.abs(image - (image * 0 + blocks)).sum(2) >= 0)
    # Decorations keep the two pixels that reach into the ground, so they look rooted.
    image[behind] = blocks[behind]

    # Things inside the rock.
    inside = Image.fromarray(image.astype(np.uint8)).convert("RGBA")
    buried = {}
    for _ in range(1500):
        x, y = int(random.integers(3, WIDTH - 4)), int(random.integers(20, HEIGHT - 3))
        what = kind[y, x]
        if what in (-1, BRICK, DIRT) or (kind[y - 1:y + 3, x - 1:x + 3] < 0).any() or any(math.hypot(x - a, y - b) < 7.5 for a, b in buried):
            continue
        buried[x, y] = what
        if what == SAND or random.random() < 0.25:
            inside.alpha_composite(deco.fossil(random), (x * BLOCK, y * BLOCK))
        else:
            shades = {JADE: MOSS, REEF: CORALS[random.integers(0, 3)], ABYSS: CYAN}[what]
            inside.alpha_composite(deco.gems(random, shades), (x * BLOCK, y * BLOCK))
            lights.append((x + 0.8, y + 0.7, shades[2], 2.6))
    image = np.array(inside)[..., :3].astype(float)

    boat = Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../mods/WorldTravel/Boats/BoatTile.png")).convert("RGBA")
    whole = Image.new("RGBA", (96, 64))
    for i in range(6):
        for j in range(4):
            whole.paste(boat.crop((i * 18, j * 18, i * 18 + 16, j * 18 + 16)), (i * 16, j * 16))
    whole = whole.resize((48, 32), Image.NEAREST)
    layer = Image.fromarray(image.astype(np.uint8)).convert("RGBA")
    layer.alpha_composite(whole, (30 * BLOCK, 22 * BLOCK - 1))
    image = np.array(layer)[..., :3].astype(float)
    for x0 in range(37 * BLOCK, 51 * BLOCK):  # The pier.
        plank = rgb("#8d5f38") if (x0 // 5) % 2 else rgb("#a8754a")
        image[23 * BLOCK:23 * BLOCK + 5, x0] = plank * (0.75 if x0 % 5 == 0 else 1)
        image[23 * BLOCK, x0] = rgb("#d6a572")
        if x0 % 32 < 3:
            image[23 * BLOCK + 5:ground[min(x0 // BLOCK, 159)] * BLOCK, x0] = rgb("#5f3f28")

    # Water: the sea, everything connected to it, and the lower part of the temple.
    wet = np.zeros(kind.shape, bool)
    wet[SEA:, :49] = True
    wet[48:, :92] = True
    wet[80:, 92:150] = True
    wet &= open_
    water = np.kron(wet, np.ones((BLOCK, BLOCK), bool)) & ~solid
    deep = np.clip((py / BLOCK - SEA) / 45, 0, 1)[..., None]
    tone = rgb("#2fa6c8") * (1 - deep) + rgb("#243a86") * deep
    image[water] = (image * 0.62 + tone * 0.38)[water]
    top = water & ~np.vstack([water[:1] * False, water[:-1]]) & ~np.vstack([solid[:1], solid[:-1]])
    image[top] = image[top] * 0.3 + rgb("#d8fbff") * 0.7
    waves = np.sin(px * 0.13 + 4 * np.sin(py * 0.05)) + np.sin(px * 0.05 - py * 0.21)
    rays = water & (px < 48 * BLOCK) & (py < 52 * BLOCK) & (np.sin((px + py * 0.6) * 0.045) + 0.5 * np.sin((px + py * 0.6) * 0.13) > 0.75)
    image[rays] = image[rays] * 0.86 + 255 * 0.14 * np.clip(1.3 - py / 420, 0, 1)[rays][:, None]
    image[water & (waves > 1.86)] *= 1.12

    # Light: the sky from above, then every glowing thing, softened by blocks.
    light = np.zeros((HEIGHT, WIDTH, 3))
    sky_light = np.where((depth <= 0)[..., None], np.array([1.0, 1.0, 1.0]), 0.0)
    under = (np.arange(HEIGHT)[:, None] > SEA) & (depth <= 0)
    sky_light[under] = np.stack([np.clip(1 - (np.mgrid[0:HEIGHT, 0:WIDTH][0][under] - SEA) * r, 0.25, 1) for r in (0.034, 0.018, 0.01)], 1)
    ys, xs = np.mgrid[0:HEIGHT, 0:WIDTH]
    for x, y, tint, reach in lights:
        fall = np.exp(-(np.hypot(xs - x, ys - y) / reach) ** 1.5)
        light += fall[..., None] * rgb(tint) / 255 * 0.85
    light = np.minimum(light, 1.25)
    spread = sky_light.copy()
    for _ in range(16):
        p = np.pad(spread, ((1, 1), (1, 1), (0, 0)), mode="edge")
        around = np.maximum.reduce([p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]])
        spread = np.maximum(spread, around * np.where(open_, 0.9, 0.7)[..., None])
    ambient = np.array([0.15, 0.17, 0.25])
    total = np.maximum(spread, 0) + light + ambient
    total = np.where((depth <= 0)[..., None] & (ys < SEA + 1)[..., None], 1.03, np.minimum(total, 1.3))
    maps = [np.array(Image.fromarray(total[..., i].astype(np.float32)).resize((size[1], size[0]), Image.BILINEAR)) for i in range(3)]
    lit = image * np.dstack(maps)
    outside = np.kron(depth <= 0, np.ones((BLOCK, BLOCK), bool)) & (py < SEA * BLOCK)
    image = np.where((outside & ~solid)[..., None], image, lit)

    # Floating sparks near the lights.
    for x, y, tint, reach in lights:
        for _ in range(int(reach / 2)):
            sx, sy = int((x + random.normal(0, reach / 2.2)) * BLOCK), int((y - abs(random.normal(0, reach / 2.5))) * BLOCK)
            if 0 <= sx < size[1] and 0 <= sy < size[0] and not solid[sy, sx]:
                image[sy, sx] = rgb(tint) * 0.8 + 50

    picture = Image.fromarray(image.clip(0, 255).astype(np.uint8))
    picture.resize((size[1] * 2, size[0] * 2), Image.NEAREST).save(sys.argv[1])


if __name__ == "__main__":
    main()
