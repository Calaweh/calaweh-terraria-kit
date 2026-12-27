"""Draws the map with the five villages as it is planned, to judge it before anything is built in the game.

usage: village_preview.py OUTPUT.png [rows]     with `rows`, one row for each village instead of one long picture
"""
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import decorations as deco
import village as v
from materials import BLOCK, COATS, noise, paint_blocks, paint_walls, rgb

DOWN = 14  # Room for the great tree.
WIDTH, HEIGHT, SEA = 456, 66, 42 + DOWN
NAMES = ["sand", "dirt", "granite", "snow", "road"]
SAND, DIRT, GRANITE, SNOW, ROAD = range(5)
random = np.random.default_rng(31)

# Height of the ground at some places. Between them it goes on evenly.
SHAPE = [(0, 48), (16, 48), (30, 45), (40, 41), (52, 38), (92, 37), (106, 35), (120, 34), (178, 34), (186, 36), (190, 41), (200, 41), (204, 36), (212, 33), (278, 33), (290, 31), (304, 33), (366, 33), (378, 30), (384, 27), (404, 27), (408, 23), (426, 23), (430, 18), (456, 18)]
VILLAGES = {"fishing": (24, 92), "farming": (108, 180), "market": (212, 278), "forest": (298, 366), "mountain": (380, 456)}


def zone(x):
    return next((name for name, (a, b) in VILLAGES.items() if a <= x < b), "wild")


def build_map():
    xs = np.arange(WIDTH)
    ground = DOWN + np.interp(xs, *zip(*SHAPE)) + 0.8 * np.sin(xs / 5.0) * np.array([zone(x) == "wild" for x in xs])
    ground = ground.round().astype(int)
    for x in range(1, WIDTH):  # Never a step that somebody cannot walk up, except at the terraces with stairs.
        if zone(x) != "mountain":
            ground[x] = np.clip(ground[x], ground[x - 1] - 1, ground[x - 1] + 1)
    yy, xx = np.mgrid[0:HEIGHT, 0:WIDTH]
    n = np.tile(noise(96, 8, 3), (1, 5))[:HEIGHT, :WIDTH] - 0.5
    depth = yy - ground[None, :]
    kind = np.where(depth > 7 + n * 9, GRANITE, DIRT)
    kind = np.where((xx + n * 14 < 56) & (depth < 9 + n * 6), SAND, kind)
    kind = np.where(xx + n * 16 > 372, GRANITE, kind)
    kind = np.where((xx + n * 16 > 392) & (depth < 1 + (xx > 420)), SNOW, kind)
    kind = np.where((xx >= 208) & (xx < 282) & (depth < 1), ROAD, kind)
    kind = np.where(((xx >= 380) & (xx < 392)) & (depth < 1), ROAD, kind)
    walls = kind.copy()
    kind = np.where(depth < 0, -1, kind)
    return kind, walls, ground, depth


def leaves(kind="green"):
    shades = {"green": ["#1c5136", "#2f7f44", "#5fae4e", "#b5dd6a"], "deep": ["#1a5236", "#2b7a44", "#58a84a", "#b4e068"], "gold": ["#7a3a1c", "#b8642a", "#e0963c", "#f8d06c"]}[kind]
    return lambda random, w, h: deco.leaf_cloud(random, w, h, shades)


def pine(random, height, snowy):
    d = v.Drawing(50, height)
    d.beam(23, height - 14, 4, 14, v.WOOD)
    ys, xs = np.mgrid[0:height, 0:50]
    layers = height // 14
    for i in range(layers, 0, -1):
        top, half = (i - 1) * (height - 18) / layers, 6 + i * 15 / layers
        t = (ys - top) / 22
        wide = half * t + 1.6 * np.sin(xs * 1.7 + i)
        mask = (t > 0) & (t < 1 + 0.08 * np.sin(xs * 1.3)) & (np.abs(xs - 25) < wide)
        value = 0.62 - (xs - 25) / 40 - t * 0.35 + 0.3 * (np.random.default_rng(i).random((height, 50)) - 0.5)
        d.fill(mask, v.ramp(("#0f2c30", "#1a4640", "#286450", "#418a5e", "#78b874"))[np.clip((value * 4).round().astype(int), 0, 4)])
        if snowy:
            d.fill(mask & (t < 0.42 + 0.14 * np.sin(xs * 0.9 + i * 2)) & (xs < 30 + 4 * t), v.rgb("#e4eefa"))
            d.fill(mask & (t < 0.42 + 0.14 * np.sin(xs * 0.9 + i * 2)) & (xs >= 27), v.rgb("#b4cce6"))
    return d.picture((14, 28, 36))


def main():
    B = BLOCK
    kind, walls, ground, depth = build_map()
    high, wide = HEIGHT * B, WIDTH * B
    py, px = np.mgrid[0:high, 0:wide]

    # Sky, clouds and three rows of far mountains and woods.
    t = np.clip(py / (SEA * B), 0, 1)[..., None]
    sky = rgb("#4a8fe0") * (1 - t) + rgb("#ffe9c8") * t ** 1.6 + rgb("#b4e2f4") * (t - t ** 1.6)
    layer = Image.fromarray(sky.clip(0, 255).astype(np.uint8)).convert("RGBA")
    for i in range(30):
        w, h = int(random.integers(70, 170)), int(random.integers(22, 48))
        layer.alpha_composite(deco.cloud(random, w, h), (int(i * wide / 30 + random.integers(0, 60)), int(random.integers(2, 120))))
    sky = np.array(layer)[..., :3].astype(float)
    x = px[0]
    rise = np.clip((x / B - 300) / 130, 0, 1)
    rough = lambda scale, seed: np.interp(x / scale, np.arange(400), np.random.default_rng(seed).random(400))
    far = DOWN * B + 250 - 60 * rough(90, 1) - 26 * rough(23, 2) - 8 * rough(7, 3) - 130 * rise
    middle = DOWN * B + 290 - 30 * rough(120, 4) - 14 * rough(31, 5) - 70 * rise
    near = DOWN * B + 316 - 14 * rough(60, 6) - 16 * np.abs(np.sin(x / 9.0)) * rough(40, 7) - 6 * rough(4, 8) - 40 * rise
    for line, tone, cap in ((far, "#9fb9dc", True), (middle, "#7fa6b8", False), (near, "#6a9c8c", False)):
        body = py > line[None, :]
        sky[body] = rgb(tone) * 0.94 + 0.06 * sky[body]
        if cap:
            snow = body & (py < line[None, :] + 26 * rise[None, :] + 8 * np.sin(px / 6.0) * rise[None, :]) & (rise[None, :] > 0.1)
            sky[snow] = rgb("#e6eefa")
        haze = np.clip((py - line[None, :]) / 110, 0, 1)[..., None] * body[..., None]
        sky = sky * (1 - haze * 0.5) + rgb("#f4ead4") * haze * 0.5
    image = sky
    underground = np.kron(depth > 0, np.ones((B, B), bool))
    image[underground] = paint_walls(walls, NAMES)[underground]
    scene = Image.fromarray(image.clip(0, 255).astype(np.uint8)).convert("RGBA")
    lights = []

    def put(picture, x, y, front=1.0):
        """Centre at block x, standing on block line y."""
        if front < 1:
            pixels = np.array(picture, float)
            pixels[..., :3] = pixels[..., :3] * front + rgb("#8fb4b8") * (1 - front)
            picture = Image.fromarray(pixels.astype(np.uint8))
        scene.alpha_composite(picture, (max(0, int(x * B - picture.width / 2)), max(0, int(y * B - picture.height + 1))))

    def build(drawing, x, y, below=0):
        picture = drawing.picture()
        left, top = int(x * B - picture.width / 2), int(y * B - picture.height + below)
        if left < 0 or left + picture.width > wide or top < 0:
            canvas = Image.new("RGBA", scene.size)
            canvas.paste(picture, (left, top))
            scene.alpha_composite(canvas)
        else:
            scene.alpha_composite(picture, (left, top))
        lights.extend((left / B + lx / B, top / B + ly / B, tone, reach) for lx, ly, tone, reach in drawing.lights)
        return left, top

    def home(style, x, **options):
        drawing, smoke, below = v.house(v.STYLES[style], random, **options)
        y = ground[int(x)]
        left, top = build(drawing, x, y, B if not v.STYLES[style].stilts else B + v.STYLES[style].stilts * B - 3 * B)
        if smoke:
            for i in range(16):
                r = 2 + i * 0.45
                sx, sy = left + smoke[0] + 5 * np.sin(i / 2.6) + i * 0.8, top + smoke[1] - 5 - i * 4.2
                puff = Image.new("RGBA", (24, 24))
                a = int(150 - i * 8)
                v.ImageDraw.Draw(puff).ellipse([12 - r, 12 - r, 12 + r, 12 + r], fill=(244, 240, 236, a))
                if sy > 14:
                    scene.alpha_composite(puff, (int(sx) - 12, int(sy) - 12))

    g = lambda x: ground[int(np.clip(x, 0, WIDTH - 1))]

    # Trees in the background first.
    for x in np.arange(96, 384, 4.2):
        name = zone(x)
        chance = {"wild": 0.75, "forest": 0.95}.get(name, 0.3)
        if random.random() < chance:
            put(deco.tree(random), x + random.uniform(-1, 1), g(x) + 0.6, 0.62)
    for x in np.arange(376, 456, 5):
        if random.random() < 0.8:
            put(pine(random, int(random.integers(60, 100)), x > 392), x, g(x) + 0.6, 0.62)

    # Fishing village.
    build(v.lighthouse(random), 42.5, g(42) + 0.6)
    for x, options in ((57, dict(width=10, floors=1, shape="gable", furniture=[v.barrel])), (71.5, dict(width=11, floors=2, shape="gambrel", furniture=[v.table, v.stove])), (86, dict(width=10, floors=1, shape="swept", furniture=[v.pots]))):
        home("fishing", x, **options)
    for x in (49, 64, 79):
        put(v.net_rack(random), x, g(x))

    # Farming village.
    for x, options in ((117, dict(width=12, floors=1, shape="hip", furniture=[v.stove, v.table])), (133, dict(width=10, floors=2, shape="gable", furniture=[v.shelf])), (174, dict(width=13, floors=1, shape="swept", furniture=[v.barrel, v.crate]))):
        home("farming", x, **options)
    build(v.windmill(random), 154, g(154) + 0.4)

    # Market town.
    for x, options in ((218, dict(width=11, floors=2, shape="gable", furniture=[v.stove, v.table])), (232, dict(width=9, floors=2, shape="gambrel", furniture=[v.loom])), (262.5, dict(width=12, floors=2, shape="hip", furniture=[v.shelf, v.shelf])), (275.5, dict(width=9, floors=1, shape="gable", furniture=[v.pots]))):
        home("market", x, **options)
    build(v.clock_tower(random), 247, g(247) + 0.4)

    # Forest village: houses on the ground and one in the great tree.
    home("forest", 306, width=11, floors=1, shape="swept", furniture=[v.shelf])
    home("forest", 360, width=11, floors=1, shape="gable", furniture=[v.barrel])
    build(v.great_tree(random, leaves("deep")), 334, g(334) + 1)
    drawing, _, _ = v.house(v.STYLES["forest"], random, width=8, floors=1, shape="swept")
    build(drawing, 341.5, g(334) - 17.5, B)

    # Mountain village on three terraces.
    home("mountain", 394, width=11, floors=1, shape="gable", furniture=[v.anvil, v.stove])
    home("mountain", 416.5, width=11, floors=2, shape="swept", furniture=[v.table, v.stove])
    home("mountain", 449, width=10, floors=1, shape="swept", furniture=[v.shelf])
    build(v.bell_gate(random), 435.5, g(435) + 0.4)

    # Trees in front.
    for x in (99, 104, 187, 207, 284, 288, 293, 298, 317.5, 350, 370, 375):
        put(deco.tree(random), x, g(x) + 0.5)
    for x, size in ((50.5, 46), (64, 54), (93.5, 60)):
        put(deco.palm(random, size), x, g(x) + 0.4)
    for x in (386.5, 404, 426.5, 443):
        put(pine(random, int(random.integers(64, 92)), x > 392), x, g(x) + 0.4)

    # Small things.
    for x in np.arange(138.5, 147, 1):
        put(v.wheat(random), x, g(x) + 0.2)
    for x in np.arange(160, 166.5, 1):
        put(v.wheat(random), x, g(x) + 0.2)
    for x in np.arange(124.5, 128, 1.5):
        put(v.cabbages(random), x, g(x))
    for thing, places in (
        (v.barrel, (66, 82.2, 225, 268.5, 365.5)), (v.crate, (81, 124, 227, 270, 401, 429)), (v.hay, (125.5, 148, 166.5, 168.6)), (v.hive, (311.8, 314, 354)), (v.sheep, (109, 183.5, 379)),
        (v.fence, (109, 111, 181, 183, 185, 311, 313, 315)), (v.sign, (97, 182, 210, 290, 377)), (v.flowers, (62, 130, 170, 296, 300, 324, 345, 353)), (v.cart, (424, 440.5)),
        (v.lamp_post, (46, 96, 129, 209, 225, 239.5, 255, 269.5, 281, 302, 381.5, 407, 423))):
        for x in places:
            put(thing(random), x, g(x))
            if thing is v.lamp_post:
                lights.append((x, g(x) - 3.4, "#ffdc8a", 4))
    put(v.fountain(random), 256, g(256))
    put(v.well(random), 103, g(103))
    for x, colors in ((240, ("#d8453a", "#f8ecd4")), (264, ("#3f7fb8", "#f8ecd4")), (228, ("#e0a030", "#fff4d4"))):
        put(v.stall(random, colors), x, g(x))

    # Little flags across the square.
    pixels = np.array(scene)
    for a, b in ((225, 241), (253, 269.5)):
        for sx in range(int(a * B), int(b * B)):
            s = (sx / B - a) / (b - a)
            y = int((DOWN + 33 - 9.5 + 4 * 1.6 * s * (1 - s)) * B)
            pixels[y, sx] = [70, 50, 50, 255]
            if (sx // 5) % 2:
                deep = 5 - abs(sx % 5 - 2) * 2
                pixels[y + 1:y + 1 + max(1, deep), sx] = [*rgb(["#d8453a", "#f0b840", "#4a8fc0", "#6ab04c"][sx // 10 % 4]), 255]
    scene = Image.fromarray(pixels)

    for x, hat in ((47.5, None), (60.5, "#d8b45a"), (69, None), (90, None), (113, "#e8c860"), (127, "#e8c860"), (146.5, "#e8c860"), (150, None), (177, None), (214.5, None), (222, None), (237, "#ffffff"), (243, None), (252, None), (260.5, None), (267, "#b8433a"), (272, None), (296, None), (303, "#3f6b3a"), (321, None), (346, None), (357, "#3f6b3a"), (384, None), (391.5, None), (399, "#d8a03c"), (412, None), (431, "#d8a03c"), (447, None)):
        put(v.villager(random, hat), x, g(x))
    for x, floor in ((330, 17.5), (71, 3)):
        put(v.villager(random), x, g(x) - floor)

    # Blocks in front of everything that reaches into the ground, with grass on them.
    image = np.array(scene)[..., :3].astype(float)
    blocks, solid = paint_blocks(kind, NAMES)
    image[solid] = blocks[solid]
    front = Image.fromarray(image.astype(np.uint8)).convert("RGBA")
    for x in range(56, WIDTH - 1):
        if kind[ground[x], x] == DIRT and random.random() < 0.6:
            tuft = deco.grass_tuft(random, COATS["dirt"])
            front.alpha_composite(tuft, (x * B + 4 - tuft.width // 2, ground[x] * B - tuft.height + 3))
    for _ in range(500):
        x, y = int(random.integers(4, WIDTH - 5)), int(random.integers(20, HEIGHT - 3))
        if depth[y, x] > 5 and kind[y, x] in (GRANITE, SAND) and random.random() < 0.3:
            what = deco.fossil(random) if kind[y, x] == SAND or random.random() < 0.3 else deco.gems(random, [["#5a3a1c", "#a8683a", "#e09a5c", "#ffe0b0"], ["#16407c", "#2a86c4", "#6fe0f0", "#f0ffff"], ["#4a2a86", "#7d4fc4", "#b98af0", "#f0d8ff"]][random.integers(3)])
            front.alpha_composite(what, (x * B, y * B))

    # The pier with a boat, and the bridge over the river.
    d = v.Drawing(wide, high)
    d.beam(17 * B, (39 + DOWN) * B, 20 * B, 5, v.STYLES["fishing"].frame)
    for x in range(18 * B, 37 * B, 4 * B):
        d.beam(x, (39 + DOWN) * B + 5, 4, (g(x // B) - 39 - DOWN) * B, v.STYLES["fishing"].frame)
        d.beam(x, (38 + DOWN) * B, 3, B, v.STYLES["fishing"].frame)
    left, right, top = 185 * B, 206 * B, (35 + DOWN) * B
    for x in range(left, right):
        s = (x - left) / (right - left)
        y = int(top - 14 * np.sin(np.pi * s))
        d.fill(d.area(x, y, 1, 5), v.ramp(v.WOOD)[3 if x % 6 else 1])
        d.fill(d.area(x, y, 1, 1), v.ramp(v.WOOD)[4])
        d.fill(d.area(x, y + 5, 1, 3), v.ramp(v.WOOD)[1])
        d.fill(d.area(x, y - 12, 1, 2), v.ramp(v.WOOD)[3])
        if x % 20 < 2:
            d.fill(d.area(x, y - 14, 1, 15), v.ramp(v.WOOD)[2 + (x % 20 == 0)])
    for s in (0.3, 0.7):
        x = int(left + (right - left) * s)
        d.beam(x, top - 4, 6, 9 * B, v.WOOD)
    front.alpha_composite(d.picture())
    boat = Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../mods/WorldTravel/Boats/BoatTile.png")).convert("RGBA")
    whole = Image.new("RGBA", (96, 64))
    for i in range(6):
        for j in range(4):
            whole.paste(boat.crop((i * 18, j * 18, i * 18 + 16, j * 18 + 16)), (i * 16, j * 16))
    front.alpha_composite(whole.resize((48, 32), Image.NEAREST), (9 * B, SEA * B - 25))
    front.alpha_composite(v.villager(random, "#d8b45a"), (22 * B, (39 + DOWN) * B - 20))
    front.alpha_composite(v.villager(random), (194 * B, int(top - 13 - 21)))
    # Stairs between the terraces.
    d = v.Drawing(wide, high)
    steps = v.surface("bricks", 60, 80, v.ramp(v.STYLES["mountain"].wall_colors), random)
    for x0, count in ((378, 6), (404, 4), (426, 5)):
        for i in range(count):
            x, y = x0 + i * 1.0, g(x0) - i
            tall = int((g(x0) + 1 - (y - 1)) * B)
            d.pixels[int((y - 1) * B):int((y - 1) * B) + tall, int(x * B):int((x + 1) * B)] = 255
            d.pixels[int((y - 1) * B):int((y - 1) * B) + tall, int(x * B):int((x + 1) * B), :3] = steps[:tall, i * B:(i + 1) * B]
            d.fill(d.area(int(x * B), int((y - 1) * B), B, 2), rgb("#c4ced4"))
            d.fill(d.area(int(x * B), int((y - 1) * B), 1, B), rgb("#3a4250"))
    front.alpha_composite(d.picture())
    image = np.array(front)[..., :3].astype(float)

    # Water.
    wet = np.kron((np.mgrid[0:HEIGHT, 0:WIDTH][0] >= SEA) & (kind < 0) & (np.mgrid[0:HEIGHT, 0:WIDTH][1] < 60), np.ones((B, B), bool)) & ~solid
    river = np.zeros_like(wet)
    river[(38 + DOWN) * B:, 180 * B:210 * B] = True
    river &= ~solid
    for body, surface_y in ((wet, SEA * B), (river, (38 + DOWN) * B)):
        deep = np.clip((py - surface_y) / 110, 0, 1)[..., None]
        tone = rgb("#48b4d0") * (1 - deep) + rgb("#23609c") * deep
        image[body] = (image * 0.5 + tone * 0.5)[body]
        waves = np.sin(px * 0.13 + 4 * np.sin(py * 0.05)) + np.sin(px * 0.05 - py * 0.21)
        image[body & (waves > 1.8)] *= 1.12
        line = body & (py < surface_y + 2)
        image[line] = image[line] * 0.3 + rgb("#e4fbff") * 0.7

    # Light: day outside, warm lamps, darker deep in the ground.
    shade = np.clip(1.06 - np.clip(depth, 0, 40) * 0.027, 0.42, 1.0)
    shade = np.kron(np.where(depth <= 0, 1.0, shade), np.ones((B, B)))[..., None]
    image = image * shade
    for x, y, tone, reach in lights:
        x0, x1 = int(max(0, (x - reach * 2) * B)), int(min(wide, (x + reach * 2) * B))
        y0, y1 = int(max(0, (y - reach * 2) * B)), int(min(high, (y + reach * 2) * B))
        fall = np.exp(-(np.hypot(px[y0:y1, x0:x1] - x * B, py[y0:y1, x0:x1] - y * B) / (reach * B)) ** 1.6)[..., None]
        image[y0:y1, x0:x1] += fall * (image[y0:y1, x0:x1] * 0.24 + 7) * rgb(tone) / 255

    picture = Image.fromarray(image.clip(0, 255).astype(np.uint8))
    if len(sys.argv) > 2:  # One row for each village.
        starts = [6, 101, 199, 285, WIDTH - 100]
        sheet = Image.new("RGB", (100 * B, (high + 8) * 5 - 8), (24, 22, 30))
        for i, start in enumerate(starts):
            sheet.paste(picture.crop((start * B, 0, (start + 100) * B, high)), (0, i * (high + 8)))
        picture = sheet
    picture.resize((picture.width * 2, picture.height * 2), Image.NEAREST).save(sys.argv[1])


if __name__ == "__main__":
    main()
