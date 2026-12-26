"""Plants, corals, crystals and ruins, drawn as small pictures. The bottom middle of a picture stands on the ground."""
import math

import numpy as np
from PIL import Image, ImageDraw

INK = (16, 14, 30, 255)


def canvas(width, height):
    image = Image.new("RGBA", (width, height))
    return image, ImageDraw.Draw(image)


def color(text, alpha=255):
    return tuple(int(text[i:i + 2], 16) for i in (1, 3, 5)) + (alpha,)


def outline(image, ink=INK):
    """Adds a dark line of one pixel around the drawing."""
    big = Image.new("RGBA", (image.width + 2, image.height + 1))
    big.paste(image, (1, 1))
    pixels = np.array(big)
    solid = pixels[..., 3] > 100
    p = np.pad(solid, 1)
    near = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & ~solid
    pixels[near] = ink
    return Image.fromarray(pixels)


def tube_coral(random, shades):
    image, draw = canvas(26, 26)
    dark, middle, light, glow = map(color, shades)
    tubes = sorted(((random.integers(9, 23), x) for x in range(3, 22, 5)), reverse=True)
    for height, x in tubes:
        x += int(random.integers(-1, 2))
        top = 26 - height
        draw.rectangle([x, top, x + 4, 25], fill=middle)
        draw.line([(x + 1, top + 1), (x + 1, 25)], fill=light)
        draw.line([(x + 4, top), (x + 4, 25)], fill=dark)
        for y in range(top + 5, 25, 4):
            draw.point([(x + 2, y), (x + 3, y + 1)], fill=dark)
        draw.rectangle([x - 1, top - 1, x + 5, top + 1], fill=light)
        draw.rectangle([x + 1, top - 1, x + 3, top], fill=glow)
    return outline(image)


def fan_coral(random, shades):
    image, draw = canvas(34, 32)
    dark, middle, light, _ = map(color, shades)

    def branch(x, y, angle, length, level):
        if level == 0 or length < 2:
            return
        x2, y2 = x + math.cos(angle) * length, y - math.sin(angle) * length
        draw.line([(x, y), (x2, y2)], fill=[light, light, middle, middle, dark][min(level, 4)], width=2 if level > 3 else 1)
        for turn in (-0.42, 0.05, 0.45):
            branch(x2, y2, angle + turn + random.normal(0, 0.09), length * 0.74, level - 1)

    branch(17, 31, math.pi / 2 + random.normal(0, 0.12), 8, 5)
    return outline(image, color("#2a1030"))


def brain_coral(random, shades):
    image, draw = canvas(20, 13)
    dark, middle, light, glow = map(color, shades)
    draw.pieslice([0, 0, 19, 25], 180, 360, fill=middle)
    draw.pieslice([2, 1, 14, 19], 180, 330, fill=light)
    for x in range(1, 19):
        for y in range(2, 13):
            if image.getpixel((x, y))[3] and math.sin(x * 1.5 + 2.2 * math.sin(y * 0.8)) > 0.55:
                draw.point((x, y), fill=dark)
    draw.line([(6, 2), (10, 1)], fill=glow)
    return outline(image)


def anemone(random, shades):
    image, draw = canvas(20, 17)
    dark, middle, light, glow = map(color, shades)
    for i in range(9):
        x = 4 + i * 1.5
        lean = (i - 4) * 0.8 + random.normal(0, 0.6)
        top = 2 + abs(i - 4) * 0.8 + random.integers(0, 2)
        draw.line([(x, 13), (x + lean * 0.5, 8), (x + lean, top)], fill=middle if i % 2 else light)
        draw.point((x + lean, top), fill=glow)
    draw.rectangle([4, 12, 16, 16], fill=dark)
    draw.line([(5, 12), (15, 12)], fill=middle)
    return outline(image)


def kelp(random, shades, height):
    image, draw = canvas(14, height)
    dark, middle, light, _ = map(color, shades)
    phase = random.random() * 6
    for y in range(height - 1, 0, -1):
        x = 7 + 2.2 * math.sin(y * 0.16 + phase)
        draw.line([(x, y), (x + 1, y)], fill=middle)
        if y % 6 == 0:
            side = 1 if (y // 6) % 2 else -1
            draw.line([(x + side, y), (x + side * 3, y - 2), (x + side * 5, y - 5)], fill=light)
            draw.line([(x + side * 2, y), (x + side * 4, y - 2)], fill=dark)
    return image


def crystals(random, shades, size=1.0):
    width, height = int(26 * size), int(30 * size)
    image, draw = canvas(width, height)
    dark, middle, light, glow = map(color, shades)
    for lean, share, thick in ((-0.75, 0.55, 3), (0.8, 0.6, 3), (-0.32, 0.8, 4), (0.4, 0.72, 4), (0.03, 1, 5)):
        thick = max(2, int(thick * size))
        length = height * share * random.uniform(0.85, 0.98)
        base_x, base_y = width / 2 + lean * 5 * size, height
        tip_x, tip_y = width / 2 + lean * length * 0.62, height - length
        shoulder_x, shoulder_y = base_x + (tip_x - base_x) * 0.72, base_y + (tip_y - base_y) * 0.72
        draw.polygon([(base_x - thick / 2, base_y), (shoulder_x - thick / 2, shoulder_y), (tip_x, tip_y), (shoulder_x + thick / 2, shoulder_y), (base_x + thick / 2, base_y)], fill=dark)
        draw.polygon([(base_x - thick / 2, base_y), (shoulder_x - thick / 2, shoulder_y), (tip_x, tip_y), (base_x, base_y)], fill=middle)
        draw.line([(base_x - thick / 4, base_y), (shoulder_x - thick / 4, shoulder_y), (tip_x, tip_y)], fill=light)
        draw.point((tip_x, tip_y + 1), fill=glow)
    return outline(image, color("#0a1838"))


def mushroom(random, shades, height):
    width = 9 + height // 2
    image, draw = canvas(width, height)
    dark, middle, light, glow = map(color, shades)
    center, cap = width // 2, max(5, height // 3)
    draw.rectangle([center - 1, cap - 1, center + 1, height], fill=color("#b9d8c4"))
    draw.line([(center + 1, cap), (center + 1, height)], fill=color("#6c9c93"))
    draw.pieslice([0, 0, width - 1, cap * 2], 180, 360, fill=middle)
    draw.arc([1, 1, width - 2, cap * 2], 190, 290, fill=light)
    draw.line([(1, cap), (width - 2, cap)], fill=dark)
    for x in range(2, width - 2, 3):
        draw.point((x, cap + 1), fill=glow)
    for _ in range(max(2, width // 4)):
        draw.point((random.integers(3, width - 3), random.integers(2, max(3, cap - 1))), fill=glow)
    return outline(image)


def vine(random, shades, length, flower=None):
    image, draw = canvas(11, length)
    dark, middle, light, _ = map(color, shades)
    phase = random.random() * 6
    for y in range(length):
        x = 5 + 1.3 * math.sin(y * 0.22 + phase)
        draw.point((x, y), fill=dark)
        if y % 3 == 0:
            side = 1 if (y // 3) % 2 else -1
            draw.line([(x + side, y), (x + side * 2, y + 1)], fill=middle)
            draw.point((x + side * 3, y + 1), fill=light)
        if flower and y % 13 == 9:
            draw.rectangle([x - 1, y - 1, x + 1, y + 1], fill=color(flower))
            draw.point((x, y), fill=color("#fff6c8"))
    return image


def leaf_cloud(random, width, height, shades):
    """A tree crown made of overlapping round clumps with single leaves on top."""
    image, draw = canvas(width, height)
    dark, middle, light, glow = map(color, shades)
    clumps = sorted(((random.uniform(0.18, 0.82) * height, random.uniform(0.16, 0.84) * width, random.uniform(0.15, 0.24) * width) for _ in range(20)), reverse=True)
    for y, x, r in clumps:
        if ((x / width - 0.5) / 0.5) ** 2 + ((y / height - 0.5) / 0.5) ** 2 > 0.75:
            continue
        draw.ellipse([x - r, y - r * 0.72, x + r, y + r * 0.72], fill=dark)
        draw.ellipse([x - r * 0.9, y - r * 0.72, x + r * 0.75, y + r * 0.45], fill=middle)
        for _ in range(int(r * 3.2)):
            a, d = random.random() * 6.28, r * math.sqrt(random.random()) * 0.85
            px, py = x + math.cos(a) * d, y + math.sin(a) * d * 0.7
            high = py < y - r * 0.12 and px < x + r * 0.3
            draw.line([(px, py), (px + 1, py)], fill=(glow if random.random() < 0.25 else light) if high else (middle if random.random() < 0.6 else dark))
    return outline(image, color("#10291f"))


def tree(random):
    image, draw = canvas(86, 104)
    dark, middle, light = color("#3b241c"), color("#694230"), color("#93684a")
    for y in range(40, 104):
        spread = 3.2 + max(0, y - 90) ** 1.5 * 0.16
        x = 43 + 2.5 * math.sin(y * 0.07)
        draw.line([(x - spread, y), (x + spread, y)], fill=middle)
        draw.line([(x + spread * 0.4, y), (x + spread, y)], fill=dark)
        if y % 5:
            draw.point((x - spread * 0.55, y), fill=light)
        if y % 7 == 0:
            draw.line([(x - 1, y), (x + 1, y + 1)], fill=dark)
    draw.line([(43, 62), (24, 44)], fill=middle, width=3)
    draw.line([(44, 56), (62, 40)], fill=middle, width=3)
    image = outline(image, color("#1c100e"))
    shades = ["#1c5136", "#2f7f44", "#5fae4e", "#b5dd6a"]
    for x, y, w, h in ((0, 22, 44, 34), (42, 18, 45, 34), (14, 0, 60, 46)):
        crown = leaf_cloud(random, w, h, shades)
        image.alpha_composite(crown, (min(x, image.width - crown.width), y))
    return image


def palm(random, height):
    image, draw = canvas(64, height + 16)
    dark, middle, light = color("#6b4526"), color("#a67442"), color("#d3a467")
    lean = random.choice([-1, 1]) * random.uniform(5, 11)
    top = None
    for i in range(height):
        y = height + 15 - i
        x = 32 + lean * (i / height) ** 1.8
        draw.line([(x - 2, y), (x + 2, y)], fill=middle)
        draw.point((x - 1, y), fill=light)
        draw.point((x + 2, y), fill=dark)
        if i % 4 == 0:
            draw.line([(x - 2, y), (x + 2, y)], fill=dark)
        top = x, y
    for angle, far in ((2.95, 25), (0.2, 25), (2.45, 23), (0.7, 23), (3.5, 21), (-0.35, 21), (1.6, 15)):
        previous = top
        for step in range(1, 13):
            t = step / 12
            point = top[0] + math.cos(angle) * far * t, top[1] - math.sin(angle) * far * t * 0.75 + 13 * t * t
            draw.line([previous, point], fill=color("#2c7d3f"), width=2)
            draw.line([(point[0], point[1]), (point[0] - 1, point[1] + 4 * (1 - t) + 1)], fill=color("#1b5a35"))
            draw.point((point[0], point[1] - 1), fill=color("#8fd35c"))
            previous = point
    for x, y in ((-2, 2), (2, 2), (0, 4)):
        draw.ellipse([top[0] + x - 1, top[1] + y - 1, top[0] + x + 1, top[1] + y + 1], fill=color("#5a3620"))
    return outline(image, color("#23140f"))


def column(random, height, broken=False):
    image, draw = canvas(20, height)
    ink, dark, middle, light, edge = map(color, ("#0d1a2c", "#1e3650", "#2e5069", "#437085", "#79a9b0"))
    top = 7 if not broken else int(height * 0.3)
    draw.rectangle([4, top, 15, height - 6], fill=middle)
    for x, tone in ((4, light), (5, edge), (8, dark), (9, light), (12, dark), (14, dark), (15, ink)):
        draw.line([(x, top), (x, height - 6)], fill=tone)
    for y in range(top + 9, height - 8, 14):
        draw.line([(4, y), (15, y)], fill=ink)
        draw.line([(5, y + 1), (14, y + 1)], fill=light)
    for y0 in ([height - 6] if broken else [height - 6, 0]):
        draw.rectangle([1, y0, 18, y0 + 5], fill=middle)
        draw.line([(1, y0), (18, y0)], fill=edge)
        draw.line([(1, y0 + 3), (18, y0 + 3)], fill=dark)
    if broken:
        for x in range(4, 16):
            draw.line([(x, top - 1), (x, top - 1 + int(random.integers(0, 6)))], fill=(0, 0, 0, 0))
    glyph = color("#6ff2ee")
    for y in range(top + 14, height - 16, 28):
        draw.line([(10, y), (10, y + 6)], fill=glyph)
        draw.point([(9, y + 1), (11, y + 3), (9, y + 5)], fill=glyph)
    return outline(image)


def arch(random):
    """An old gate on the hills with a missing stone, overgrown."""
    image, draw = canvas(72, 74)
    shades = [color(c) for c in ("#2b3a3a", "#4d6360", "#6f8a82", "#a3bba8")]

    def stone(x, y, w, h, tone):
        draw.rectangle([x, y, x + w, y + h], fill=shades[tone], outline=shades[0])
        draw.line([(x + 1, y + 1), (x + w - 2, y + 1)], fill=shades[3])
        draw.point([(x + int(random.integers(2, w - 1)), y + int(random.integers(3, h))) for _ in range(3)], fill=shades[0])

    for x in (1, 58):
        for i, y in enumerate(range(36, 74, 8)):
            stone(x + (i % 2), y, 11, 7, 1 + (i + x) % 2)
    for i, angle in enumerate(range(8, 173, 15)):
        if i == 7:
            continue
        a = math.radians(angle)
        stone(round(35.5 - math.cos(a) * 28.5) - 5, round(35 - math.sin(a) * 28.5) - 5, 10, 10, 1 + i % 2)
    for _ in range(90):
        x, y = int(random.integers(0, 72)), int(random.integers(0, 66))
        if image.getpixel((x, y))[3]:
            draw.line([(x, y), (x, y + int(random.integers(1, 6)))], fill=color(random.choice(["#2f8a3e", "#58b64c", "#1f5a31"])))
    return outline(image, color("#141c1e"))


def shell_pile(random):
    image, draw = canvas(16, 7)
    for _ in range(4):
        x, y = random.integers(1, 12), random.integers(2, 5)
        base = random.choice(["#f2b8a0", "#fbe9d0", "#d98f8f", "#c9b2d6"])
        draw.pieslice([x, y, x + 5, y + 6], 180, 360, fill=color(base))
        draw.point((x + 2, y + 1), fill=color("#ffffff"))
        draw.line([(x + 2, y + 1), (x + 2, y + 3)], fill=color("#9b6a62"))
    return outline(image, color("#5b3b33"))


def starfish(random):
    image, draw = canvas(9, 8)
    for i in range(5):
        a = -math.pi / 2 + i * 2 * math.pi / 5
        draw.line([(4, 4), (4 + math.cos(a) * 4, 4 + math.sin(a) * 4)], fill=color("#ef7d57"), width=2)
    draw.point((4, 4), fill=color("#ffd2a0"))
    return image


def grass_tuft(random, shades):
    image, draw = canvas(10, 9)
    for i in range(6):
        x = 1 + i * 1.5
        draw.line([(x, 8), (x + random.normal(0, 1.4), random.integers(0, 5))], fill=color(shades[random.integers(1, 4)]))
    if random.random() < 0.35:
        draw.rectangle([4, 0, 5, 1], fill=color(random.choice(["#ff8fb0", "#ffe27a", "#c6a4ff"])))
    return image


def jellyfish(random, shades):
    image, draw = canvas(15, 24)
    dark, middle, light, glow = (color(c, 220) for c in shades)
    for x in range(3, 13, 3):
        for y in range(7, int(random.integers(15, 23))):
            draw.point((x + round(1.2 * math.sin(y * 0.7 + x)), y), fill=middle if y % 2 else light)
    draw.pieslice([0, 0, 14, 15], 180, 360, fill=middle)
    draw.arc([1, 1, 13, 14], 190, 300, fill=glow)
    draw.line([(1, 7), (13, 7)], fill=dark)
    draw.ellipse([5, 3, 9, 6], fill=glow)
    return image


def fish(random, shades):
    image, draw = canvas(11, 7)
    dark, middle, light, _ = map(color, shades)
    draw.ellipse([1, 1, 8, 5], fill=middle)
    draw.line([(3, 2), (6, 2)], fill=light)
    draw.polygon([(8, 3), (10, 0), (10, 6)], fill=dark)
    draw.point((2, 3), fill=INK)
    return image if random.random() < 0.5 else image.transpose(Image.FLIP_LEFT_RIGHT)


def cloud(random, width, height):
    image, draw = canvas(width, height)
    puffs = []
    for i in range(12):
        x = (i + 0.8) / 12.6 * width
        tall = 1 - (abs(x / width - 0.5) * 2) ** 1.6
        puffs.append((x, height - 2 - tall * random.uniform(0.25, 0.62) * height, (0.07 + 0.07 * tall) * width * random.uniform(0.8, 1.15)))
    for tone, up, shrink in (("#a9c8e4", 0, 1.0), ("#d3e5f4", 2, 0.92), ("#f3f9fd", 4, 0.74), ("#ffffff", 6, 0.5)):
        for x, y, r in puffs:
            q = r * shrink
            draw.ellipse([x - q - up * 0.4, y - q * 0.85 - up, x + q - up * 0.4, y + q * 0.85 - up], fill=color(tone))
    pixels = np.array(image)
    pixels[height - 2:] = 0
    return Image.fromarray(pixels)


def stalactite(random, shades, length):
    width = 7 + length // 4
    image, draw = canvas(width, length)
    dark, middle, light, glow = map(color, shades)
    for y in range(length):
        half = (width / 2 - 1) * (1 - y / length) ** 1.4
        x = width / 2 + math.sin(y * 0.5) * 0.4
        draw.line([(x - half, y), (x + half, y)], fill=middle)
        draw.point((x - half + 0.6, y), fill=light)
        draw.line([(x + half * 0.4, y), (x + half, y)], fill=dark)
        if y % 6 == 3:
            draw.line([(x - half * 0.5, y), (x + half, y)], fill=dark)
    draw.point((width // 2, length - 1), fill=glow)
    return outline(image)


def lantern(random, chain):
    """A shell-shaped lamp on a chain."""
    image, draw = canvas(15, chain + 17)
    for y in range(0, chain, 3):
        draw.line([(7, y), (7, y + 1)], fill=color("#79a9b0"))
        draw.point((7, y + 2), fill=color("#2e5069"))
    draw.polygon([(7, chain - 1), (1, chain + 4), (13, chain + 4)], fill=color("#437085"))
    draw.line([(7, chain - 1), (1, chain + 4)], fill=color("#9fd0d2"))
    draw.rectangle([2, chain + 5, 12, chain + 12], fill=color("#5fd9e8"))
    draw.rectangle([4, chain + 6, 10, chain + 11], fill=color("#c9fbf8"))
    for x in (2, 7, 12):
        draw.line([(x, chain + 5), (x, chain + 12)], fill=color("#2e5069"))
    draw.polygon([(3, chain + 13), (11, chain + 13), (7, chain + 16)], fill=color("#437085"))
    return outline(image)


def gems(random, shades):
    """A small vein inside the rock."""
    image, draw = canvas(14, 12)
    dark, middle, light, glow = map(color, shades)
    for _ in range(5):
        x, y = random.integers(1, 10), random.integers(1, 8)
        draw.polygon([(x, y + 2), (x + 1, y), (x + 3, y + 1), (x + 3, y + 3), (x + 1, y + 4)], fill=middle, outline=dark)
        draw.point((x + 1, y + 1), fill=glow)
        draw.point((x + 2, y + 2), fill=light)
    return image


def fossil(random):
    image, draw = canvas(20, 16)
    bone, shade = color("#e6dcbc"), color("#9c8a66")
    if random.random() < 0.5:  # A coiled shell.
        for i in range(60):
            a, r = i * 0.27, 0.6 + i * 0.105
            x, y = 9 + math.cos(a) * r, 8 + math.sin(a) * r
            draw.point((x, y), fill=bone)
            draw.point((x + 0.8, y + 0.8), fill=shade)
    else:  # The spine of a fish.
        draw.line([(4, 8), (18, 8)], fill=bone)
        draw.ellipse([0, 5, 5, 11], fill=bone)
        draw.point((2, 7), fill=INK)
        for x in range(7, 18, 2):
            h = 4 - abs(x - 9) // 3
            draw.line([(x, 8 - h), (x + 1, 8)], fill=bone)
            draw.line([(x, 8 + h), (x + 1, 8)], fill=shade)
    return image


def small_tuft(random, shades):
    image, draw = canvas(8, 8)
    for x in range(0, 8):
        if random.random() < 0.8:
            top = int(random.integers(1, 6))
            draw.line([(x, 7), (min(7, max(0, x + int(random.integers(-1, 2)))), top)], fill=color(shades[random.integers(1, 4)]))
    return image
