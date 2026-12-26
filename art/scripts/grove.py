"""The mossy stone arch on the hills and the glowing mushroom cave. Same way of shading as the goblins and the temple.

usage: grove.py PREVIEW.png
"""
import math
import sys

import numpy as np
from PIL import Image

from shading import Canvas, limb, oval, polygon, ramp

STONE = ramp("#1b262b", "#31454a", "#4b655f", "#6d8774", "#9aad8a", "#d6dcae")
CORE = ramp("#121a20", "#1c2a30", "#283b3f", "#35504f")  # Behind a stone that fell out.
LEAF = [(24, 66, 44), (44, 116, 58), (92, 172, 70), (176, 216, 98)]
CAP = ramp("#0b2147", "#0f4568", "#127f8c", "#25b8a4", "#7ce9bd", "#ecffd2")
OLD_CAP = ramp("#1a1b4a", "#2c3a78", "#3672a0", "#4fb0b8", "#9be8cc", "#f2ffe0")
STEM = ramp("#1e4a5c", "#3f7f86", "#7db5a6", "#bfe0c0", "#f1f6d6")
GILLS = ramp("#0f3f58", "#1f8f8f", "#6fe6bd", "#dcffcf")
SPOT, GLOW = np.array((222, 255, 214)), np.array((120, 255, 206))
OUTLINE, STONE_OUTLINE = (7, 17, 36), (16, 22, 27)


def turn(x, y, angle):
    return x * math.cos(angle) - y * math.sin(angle), x * math.sin(angle) + y * math.cos(angle)


# ---- The arch ----

def stone(canvas, random, points, tone=0.0, colors=STONE):
    """One block with chipped corners, grain and sometimes a crack."""
    middle = np.mean(points, 0)
    corners = []
    for i, (x, y) in enumerate(points):
        before, after = points[i - 1], points[(i + 1) % len(points)]
        chip = float(random.uniform(0.6, 1.7))
        for other in (before, after):
            length = math.dist((x, y), other)
            corners.append((x + (other[0] - x) * chip / length, y + (other[1] - y) * chip / length))
    grain = np.kron(random.normal(0, 0.075, (canvas.height // 2 + 1, canvas.width // 2 + 1)), np.ones((2, 2)))[:canvas.height, :canvas.width]
    inside = canvas.part(polygon(corners), colors, roundness=1.5, contrast=1.0, detail=grain + tone, base=0.36)
    for _ in range(2):
        x, y = middle + random.normal(0, 2.2, 2)
        canvas.dot(x, y, colors[1], inside)
        canvas.dot(x + 1, y + 1, colors[4], inside)
    if random.random() < 0.4:
        x, y = middle + random.uniform(-2, 2, 2)
        crack = [(x, y - 4), (x + 1.4, y - 1.5), (x - 0.4, y + 0.6), (x + 1, y + 3.4)]
        canvas.line(crack, colors[1], 0.8, inside)
    return inside


def ivy(canvas, random, x, y, length):
    """A thin stem with leaves on both sides that get smaller."""
    for i in range(length):
        px = x + 1.4 * math.sin(i * 0.33 + x)
        canvas.dot(px, y + i, LEAF[0])
        if i % 3 == 1:
            side = 1 if (i // 3) % 2 else -1
            canvas.dot(px + side, y + i, LEAF[1])
            canvas.dot(px + side, y + i - 1, LEAF[2])
            if i < length * 0.7:
                canvas.dot(px + side * 2, y + i, LEAF[2])
                canvas.dot(px + side * 2, y + i - 1, LEAF[3])


def moss(canvas, random, chance=0.7):
    """Grows on edges that look up and hangs down a little: bright on top, dark at the ends."""
    solid = canvas.pixels[..., 3] > 0
    top = solid & ~np.vstack([np.zeros((1, canvas.width), bool), solid[:-1]])
    wave = np.convolve(random.random(canvas.width + 6), np.ones(7) / 7, "valid")
    for y, x in np.argwhere(top):
        if wave[x] < 1 - chance and random.random() > 0.15:
            continue
        length = int(1 + 5 * max(0, wave[x] - 0.3) + random.integers(0, 3))
        for i in range(length):
            if y + i < canvas.height and solid[y + i, x]:
                canvas.dot(x, y + i, LEAF[3 if i == 0 and random.random() < 0.6 else 2 if i < 2 else 1 if i < length - 1 else 0])


def fern(canvas, random, x, y, height, count=5):
    for i in range(count):
        lean = (i / (count - 1) - 0.5) * 2
        tip = x + lean * height * 0.9, y - height * (1 - 0.45 * abs(lean))
        bend = x + lean * height * 0.35, y - height * 0.7 * (1 - 0.2 * abs(lean))
        for t in np.linspace(0, 1, 16):
            px = (1 - t) ** 2 * x + 2 * t * (1 - t) * bend[0] + t * t * tip[0]
            py = (1 - t) ** 2 * y + 2 * t * (1 - t) * bend[1] + t * t * tip[1]
            canvas.dot(px, py, LEAF[min(3, int(t * 3.3) + (lean < 0))])


def stone_arch(random):
    """Wedge-shaped stones on two pillars, with a carved keystone. One stone of the outer ring fell down and lies beside the gate."""
    canvas = Canvas(80, 80)
    cx, cy, inner, middle, outer = 39.5, 39.5, 21.5, 25.5, 35
    ring = lambda a, r: (cx - math.cos(a) * r, cy - math.sin(a) * r)
    # The dark core shows in the gaps, so nothing floats.
    core = [ring(a, outer - 2.5) for a in np.linspace(0, math.pi, 40)] + [ring(a, inner + 1) for a in np.linspace(math.pi, 0, 40)]
    canvas.part(polygon(core), CORE, roundness=1, base=0.45)
    for left, right in ((cx - outer + 2, cx - inner - 1), (cx + inner + 1, cx + outer - 2)):
        canvas.part(polygon([(left, cy - 1), (right, cy - 1), (right, 79), (left, 79)]), CORE, roundness=1, base=0.45)

    for side in (-1, 1):
        far, near = cx + side * outer, cx + side * inner
        # Pillars: long and short stones take turns, as a mason would lay them.
        heights, y = (8, 7, 8, 6), cy + 5
        for i, height in enumerate(heights):
            split = far + (near - far) * ((0.62 if i % 2 else 0.36) + float(random.uniform(-0.05, 0.05)))
            lean = float(random.uniform(-0.5, 0.5))
            for a, b in ((far, split), (split, near)):
                a, b = min(a, b), max(a, b)
                stone(canvas, random, [(a + lean, y), (b + lean, y), (b + lean, y + height), (a + lean, y + height)], float(random.uniform(-0.1, 0.1)) - (0.07 if side > 0 else 0))
            y += height
        # Capital above and base below stand out.
        stone(canvas, random, [(min(far, near) - 2, cy - 0.5), (max(far, near) + 2, cy - 0.5), (max(far, near) + 1, cy + 5), (min(far, near) - 1, cy + 5)], 0.08)
        stone(canvas, random, [(min(far, near) - 1.5, y), (max(far, near) + 1.5, y), (max(far, near) + 3, 80), (min(far, near) - 3, 80)], -0.02)

    # Outer ring, then the narrow inner ring on top of it.
    count = 11
    for i in range(count):
        if i in (7, count // 2):
            continue
        a, b = math.pi * i / count + 0.012, math.pi * (i + 1) / count - 0.012
        loose = 1.2 if i == 8 else float(random.uniform(-0.4, 0.6))
        points = [ring(a, middle - 1), ring(a, outer + loose), ring((a + b) / 2, outer + loose + 0.6), ring(b, outer + loose), ring(b, middle - 1)]
        stone(canvas, random, points, float(random.uniform(-0.11, 0.11)))
    for i in range(17):
        a, b = math.pi * i / 17 + 0.01, math.pi * (i + 1) / 17 - 0.01
        stone(canvas, random, [ring(a, inner), ring(a, middle), ring(b, middle), ring(b, inner)], 0.05 if i % 2 else -0.09)
    key = [(cx - 4, cy - inner + 2.5), (cx - 6.4, cy - outer - 3), (cx + 6.4, cy - outer - 3), (cx + 4, cy - inner + 2.5)]
    face = stone(canvas, random, key, 0.02)
    # A trident, the sign of the temple below.
    top = cy - outer + 1.5
    field = face & (abs(canvas.grid()[1] - cx) < 5) & (abs(canvas.grid()[0] - top - 6) < 6)
    canvas.pixels[field, :3] = STONE[np.where((canvas.grid()[1] < cx - 1), 4, 3)][field]  # A smooth place for the sign.
    for y, row in enumerate(("#..#..#", "#..#..#", "#..#..#", "##.#.##", ".#####.", "...#...", "...#...", "..###..", "...#...")):
        for x, mark in enumerate(row):
            if mark == "#":
                canvas.dot(cx + x - 3, top + 2 + y, STONE[0], face)

    moss(canvas, random, 0.62)
    # The stone that fell, half in the ground.
    lying = [(turn(x, y, 0.5)[0] + 49, turn(x, y, 0.5)[1] + 75.5) for x, y in ((-4.5, -4), (3.5, -4.5), (5, 4), (-5.5, 4))]
    stone(canvas, random, lying, 0.04)
    for x, y, length in ((7, 30, 25), (12, 20, 14), (30, 14, 11), (52, 15, 17), (70, 34, 21), (73, 42, 11)):
        ivy(canvas, random, x, y, length)
    for x, height in ((3, 9), (16, 7), (43, 5), (62, 8), (76, 10)):
        fern(canvas, random, x, 79, height)
    return canvas.picture(STONE_OUTLINE)


# ---- The mushrooms ----

def light_up(canvas, x, y, reach, tone, strength, within=None):
    ys, xs = np.mgrid[0:canvas.height, 0:canvas.width]
    amount = np.round(np.clip(1 - np.hypot(xs - x, (ys - y) * 1.3) / reach, 0, 1) * 5) / 5 * strength
    solid = canvas.pixels[..., 3] > 0
    if within is not None:
        solid = solid & within
    canvas.pixels[solid, :3] += ((tone - canvas.pixels[..., :3]) * amount[..., None])[solid]


def cap(canvas, random, x, y, width, height, lean=0.0, colors=CAP, spots=5, drops=True, pointed=0.0):
    """A dome seen a little from below: skin with spots, a rolled rim, and glowing gills underneath. `y` is the rim."""
    half, depth = width / 2, max(1.6, width * 0.15)
    place = lambda px, py: (x + turn(px, py, lean)[0], y + turn(px, py, lean)[1])
    # Gills: an oval below the rim, brightest near the stem.
    under = canvas.part(polygon([place(math.cos(a) * half * 0.93, math.sin(a) * depth) for a in np.linspace(0, 2 * math.pi, 40)]), GILLS, roundness=1, base=0.45, edge=False)
    if width > 12:
        light_up(canvas, *place(0, depth * 0.4), half * 0.8, SPOT, 0.5, under)
        for i in np.linspace(-0.9, 0.9, max(5, int(width / 3))):
            canvas.line([place(i * half * 0.55, 0), place(i * half, depth)], GILLS[1], 0.6, under)

    def outline(size=1.0):
        points = []
        for a in np.linspace(math.pi, 0, 36):
            up = math.sin(a)
            shape = up ** (0.8 + pointed)
            rim = 1 + 0.05 * (1 - up)
            points.append(place(math.cos(a) * half * rim * size * (1 - pointed * 0.35 * up), -shape * height * size))
        return points

    roll = [place(px, depth * 0.25 * math.sqrt(max(0, 1 - (px / half) ** 2)) + 0.35 * math.sin(px * 1.7)) for px in np.linspace(half * 1.04, -half * 1.04, 24)]
    ys, xs = np.mgrid[0:canvas.height, 0:canvas.width]
    fall = (ys - (y - height)) / max(1, height)  # Darker towards the rim, which makes it round.
    bands = 0.035 * np.sin((xs - x) * 0.9 + 2 * fall)
    skin = canvas.part(polygon(outline() + roll), colors, roundness=max(1.2, width * 0.09), contrast=0.8, detail=0.1 - 0.36 * fall + bands, base=0.38)
    if width <= 9:
        canvas.dot(*place(-half * 0.35, -height * 0.62), colors[5], skin)
        return skin
    # Light from the gills catches the rolled rim.
    for px in np.linspace(-half * 0.92, half * 0.92, int(width * 1.5)):
        rx, ry = place(px, depth * 0.12 * math.sqrt(max(0, 1 - (px / half) ** 2)))
        if (int(rx) % 5) != 0:
            canvas.dot(rx, ry, colors[3] if px < half * 0.35 else colors[2], skin)
    # Spots become flatter towards the sides.
    for i in range(spots):
        t = (i + 0.5) / spots * 2 - 1 + float(random.uniform(-0.12, 0.12))
        high = float(random.uniform(0.28, 0.78)) if abs(t) < 0.55 else float(random.uniform(0.2, 0.42))
        px, py = place(t * half * 0.84 * math.sqrt(max(0.05, 1 - high * 0.55)), -height * high)
        size = width * float(random.uniform(0.035, 0.07)) + 0.35
        canvas.part(oval(px + 0.6, py + 0.7, size * (1 - 0.35 * abs(t)) + 0.5, size * 0.75 + 0.3), np.array([colors[2]] * 3), edge=False)
        canvas.part(oval(px, py, size * (1 - 0.35 * abs(t)), size * 0.75), np.array([colors[4], colors[4], SPOT, SPOT]), roundness=0.6, base=0.7, edge=False)
    canvas.line([place(-half * 0.62, -height * 0.66), place(-half * 0.3, -height * 0.9)], colors[5], 0.9, skin)
    if drops:  # Threads with glowing drops hang from the rim.
        for i in range(max(2, int(width / 7))):
            px = float(random.uniform(-0.7, 0.7)) * half
            sx, sy = place(px, depth * 0.75)
            length = int(random.integers(1, max(2, int(width / 7))))
            for j in range(length):
                canvas.dot(sx, sy + j, GILLS[2])
            canvas.dot(sx, sy + length, SPOT)
    return skin


def stem(canvas, random, points, widths, ring=None):
    body = canvas.part(limb(points, widths), STEM, roundness=1.1, contrast=1.1, base=0.26)
    for (x0, y0), (x1, y1) in zip(points, points[1:]):  # Fibres.
        for t in np.linspace(0.1, 0.95, 5):
            canvas.dot(x0 + (x1 - x0) * t + float(random.uniform(-1.2, 1.2)), y0 + (y1 - y0) * t, STEM[2], body)
    if ring:
        x, y, width = ring
        canvas.part(polygon([(x - width * 0.32, y - 1.5), (x + width * 0.32, y - 1.5), (x + width * 0.56, y + 1.6), (x + width * 0.2, y + 0.9), (x - width * 0.15, y + 2), (x - width * 0.56, y + 1.2)]), STEM, roundness=0.8, base=0.62)


def foot(canvas, random, x, width):
    """Moss and small stones where it grows out of the ground."""
    bottom = canvas.height - 1
    for i in range(-width, width + 1):
        high = int(max(0, (1 - abs(i) / (width + 1)) * 3 + random.uniform(-0.8, 0.9)))
        for j in range(high + 1):
            canvas.dot(x + i, bottom - j, CAP[4] if j == high and random.random() < 0.6 else CAP[3 if j == high else 2 if j else 1])


def giant_mushroom(random, kind):
    canvas = Canvas(40, 48)
    if kind == 0:  # The classic one, with two young ones.
        stem(canvas, random, [(19, 48), (18.2, 36), (20, 24), (20, 13)], [8, 5.2, 4.2, 5], (19.4, 24.5, 8))
        cap(canvas, random, 20, 15, 35, 13.5, -0.04, spots=7)
        stem(canvas, random, [(31, 48), (32, 41)], [2.6, 2]); cap(canvas, random, 32, 41, 9.5, 5, 0.1, spots=2, drops=False)
        stem(canvas, random, [(9, 48), (8, 43.5)], [2.2, 1.7]); cap(canvas, random, 8, 43.5, 7, 3.8)
    elif kind == 1:  # Two on one trunk.
        stem(canvas, random, [(18, 48), (19, 39), (25, 27), (25, 14)], [8.4, 6, 4.4, 4.4], (25, 23.5, 7.6))
        stem(canvas, random, [(18, 40), (11, 34), (10, 27)], [4.6, 3.4, 3.2])
        cap(canvas, random, 10.5, 28.5, 18, 8, -0.1, OLD_CAP, spots=4)
        cap(canvas, random, 25, 14.5, 27, 12, 0.05, spots=6)
    elif kind == 2:  # A tall bell.
        stem(canvas, random, [(20, 48), (21.4, 37), (19.6, 22)], [7, 4.6, 4], None)
        cap(canvas, random, 19.6, 25, 24, 23, 0.03, spots=8, pointed=0.32)
        stem(canvas, random, [(31, 48), (32.5, 38)], [2.8, 2]); cap(canvas, random, 32.5, 38.5, 9.5, 8.5, 0.08, spots=2, pointed=0.32, drops=False)
        stem(canvas, random, [(10, 48), (8.4, 41)], [2.6, 1.9]); cap(canvas, random, 8.4, 41.5, 9.5, 7.5, -0.1, spots=2, pointed=0.32, drops=False)
    else:  # An old, wide one that leans; small ones grow on its trunk.
        stem(canvas, random, [(14, 48), (15, 38), (20, 26), (21, 17)], [8.6, 5.8, 4.6, 5], (18.6, 28, 8.4))
        cap(canvas, random, 20.5, 18, 36, 10, 0.12, OLD_CAP, spots=8)
        for x, y, width in ((20.4, 38.5, 9), (11.8, 34, 7.5), (19, 44, 7)):
            cap(canvas, random, x, y, width, 3.2, 0.05, spots=0, drops=False)
    foot(canvas, random, {0: 19, 1: 18, 2: 20, 3: 14}[kind], 9)
    return canvas.picture(OUTLINE)


def mushroom(random, kind):
    canvas = Canvas(24, 24)
    if kind == 0:
        stem(canvas, random, [(11, 24), (11.6, 17), (12, 9)], [4.4, 2.9, 2.8]); cap(canvas, random, 12, 10, 19, 8.5, -0.05, spots=5)
    elif kind == 1:
        stem(canvas, random, [(15, 24), (15.6, 15), (15, 9)], [3.8, 2.6, 2.6]); cap(canvas, random, 15, 9.5, 15, 8, 0.06, spots=4)
        stem(canvas, random, [(7, 24), (6, 17)], [2.9, 2.1]); cap(canvas, random, 6, 17.5, 10.5, 5.5, -0.12, OLD_CAP, spots=2, drops=False)
    elif kind == 2:
        for x, y, width, height, lean in ((18.5, 15, 8.5, 7, 0.12), (4.8, 17, 8, 6, -0.12), (11.5, 11, 11, 10.5, 0)):
            stem(canvas, random, [(11.5 + (x - 11.5) * 0.45, 24), (x, y)], [2.8, 1.9]); cap(canvas, random, x, y, width, height, lean, spots=3, drops=False, pointed=0.32)
    else:
        stem(canvas, random, [(10, 24), (9.6, 16), (12, 9)], [4.2, 2.8, 2.6]); cap(canvas, random, 12, 9.5, 20, 6.5, 0.1, OLD_CAP, spots=5)
        cap(canvas, random, 14, 19, 7, 3, 0.05)
    foot(canvas, random, 11, 6)
    return canvas.picture(OUTLINE)


def small_mushroom(random, kind):
    """Buttons with a visible stem, two or three together."""
    canvas = Canvas(16, 8)
    groups = (((5, 4, 7.5, 3.4), (11.6, 5.6, 5, 2.3)), ((10, 3.8, 7.5, 3.2), (4, 5.4, 5.4, 2.4)), ((8, 3.6, 6.4, 3), (3, 5.6, 4.6, 2.1), (13, 5.2, 4.8, 2.3)), ((6.5, 4.2, 8.6, 3), (13, 5.8, 4.4, 2)))
    for i, (x, y, width, height) in enumerate(groups[kind]):
        canvas.part(limb([(x, 8), (x, y)], [1.9, 1.7]), STEM, roundness=0.6, base=0.65, edge=False)
        cap(canvas, random, x, y, width, height, 0, OLD_CAP if (i + kind) % 3 == 1 else CAP)
    for x in range(1, 15):
        if random.random() < 0.55:
            canvas.dot(x, 7, CAP[3 if random.random() < 0.5 else 2])
    return canvas.picture(OUTLINE)


def glowing_grass(random, kind):
    """Bent blades, dark at the root and bright at the tip. Some carry a bead of light."""
    canvas = Canvas(8, 8)
    colors = np.array([CAP[1], CAP[2], CAP[3], CAP[4]])
    for i, x in enumerate(np.linspace(0.6, 7, 5 + kind % 2)):
        height, lean = float(random.uniform(3, 6.6)), float(random.normal(0, 1.5))
        for t in np.linspace(0, 1, 9):
            canvas.dot(min(7, max(0, x + lean * t * t)), 7 - height * t, colors[min(3, int(t * 3.2))])
    if kind % 3 == 0:
        x = int(random.integers(2, 6))
        for y in range(2, 8):
            canvas.dot(x, y, STEM[1 if y > 4 else 2])
        for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)):
            canvas.dot(x + dx, dy, SPOT if dx + dy == 0 else CAP[4])
    return Image.fromarray(canvas.pixels.astype(np.uint8))


def pictures():
    """name -> pictures. Every picture has its own random numbers, so that one can change alone."""
    own = np.random.default_rng
    return {
        "StoneArch": [stone_arch(own(3))],
        "GiantMushroom": [giant_mushroom(own(20 + k), k) for k in range(4)],
        "Mushroom": [mushroom(own(30 + k), k) for k in range(4)],
        "SmallMushroom": [small_mushroom(own(40 + k), k) for k in range(4)],
        "MossTuft": [glowing_grass(own(50 + k), k) for k in range(6)],
    }


if __name__ == "__main__":
    rows = list(pictures().values())
    sheet = Image.new("RGBA", (max(sum(p.width + 4 for p in row) for row in rows), sum(max(p.height for p in row) + 4 for row in rows)), (52, 78, 84, 255))
    y = 0
    for row in rows:
        x = 0
        for picture in row:
            sheet.paste(picture, (x, y), picture)
            x += picture.width + 4
        y += max(p.height for p in row) + 4
    sheet.resize((sheet.width * 5, sheet.height * 5), Image.NEAREST).save(sys.argv[1])
