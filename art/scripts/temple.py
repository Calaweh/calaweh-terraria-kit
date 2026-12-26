"""The landmarks of the sunken temple: the giant clam and the guardian in the lit arch. Same way of shading as the goblins."""
import math

import numpy as np
from PIL import Image

from shading import Canvas, limb, oval, polygon, ramp

OUTLINE = (13, 14, 32)
SHELL = ramp("#1f1a44", "#352c6b", "#54469a", "#7a69c4", "#a99be4", "#e6dcff")
NACRE = ramp("#2c1f55", "#4a3580", "#7c5bab", "#b288cf", "#e3b9e4", "#fff0f6")
FLESH = ramp("#4d1746", "#8a2c6a", "#c64f8b", "#f0809f", "#ffb8b8", "#fff0df")
PEARL = ramp("#3a7fa6", "#6cbad0", "#a5e6e6", "#d6fbf4", "#ffffff")
STONE = ramp("#14243a", "#223c55", "#365a70", "#527c8d", "#7ba7ae", "#b9dcd6")
FAR_STONE = ramp("#101d30", "#1a2f46", "#28465c", "#3a5f72", "#527c8a")
BRONZE = ramp("#2d2a2c", "#4f4a38", "#7c7145", "#ad9a55", "#e3d187")
CORAL = ramp("#6d1f4c", "#b13c69", "#ea6d83", "#ffab9d", "#ffe3c9")
MOSS = [(24, 92, 84), (42, 142, 112), (110, 208, 146)]
GLOW = [(38, 150, 178), (104, 236, 232), (232, 255, 250)]


def light_up(canvas, x, y, reach, tone, strength):
    """Lets a lamp shine on what is already drawn."""
    ys, xs = np.mgrid[0:canvas.height, 0:canvas.width]
    amount = np.clip(1 - np.hypot(xs - x, ys - y) / reach, 0, 1)
    amount = np.round(amount * 5) / 5 * strength  # In steps, so that it stays pixel art.
    solid = canvas.pixels[..., 3] > 0
    canvas.pixels[solid, :3] += ((np.array(tone) - canvas.pixels[..., :3]) * amount[..., None])[solid]


def grow_moss(canvas, random, count, longest=5, within=None):
    """Hangs from edges that look up."""
    solid = canvas.pixels[..., 3] > 0
    top = solid & ~np.vstack([np.zeros((1, canvas.width), bool), solid[:-1]])
    if within is not None:
        top &= within
    places = np.argwhere(top)
    for y, x in places[random.permutation(len(places))[:count]]:
        length = int(random.integers(1, longest + 1))
        for i in range(length):
            if y + i < canvas.height and solid[y + i, x]:
                canvas.dot(x, y + i, MOSS[2 if i == 0 else 1 if i < length - 1 else 0])


def barnacle(canvas, x, y, size=2.0):
    canvas.part(oval(x, y, size, size * 0.85), STONE, roundness=0.8, base=0.6)
    canvas.dot(x, y - 0.4, STONE[0])


def small_coral(canvas, x, y, height, random):
    """A short trunk that forks twice."""
    fork = x, y - height * 0.35
    ends = []
    for lean, share in ((-0.62, 0.8), (-0.12, 1.0), (0.6, 0.72)):
        tall = height * share * float(random.uniform(0.9, 1.05))
        bend = x + lean * height * 0.75, y - tall * 0.62
        ends += [([fork, bend, (bend[0] + lean * 1.2, y - tall)]), ([bend, (bend[0] + (2.6 if lean < 0.2 else -2.4), y - tall * 0.86)])]
    canvas.part(limb([(x, y), fork], [3.2, 2.4]), CORAL, roundness=0.8, base=0.4)
    for branch in ends:
        canvas.part(limb(branch, [1.9] * len(branch)), CORAL, roundness=0.6, base=0.5, edge=False)
        canvas.dot(*branch[-1], CORAL[4])


def giant_clam(random):
    """An open shell. The glowing pearl lies on a frilled mantle."""
    canvas = Canvas(96, 64)
    ys, xs = np.mgrid[0:64, 0:96]
    middle, hinge = 48, 44
    around = np.arctan2(hinge - ys, xs - middle)
    distance = np.hypot((xs - middle) / 45, (ys - hinge) / 41)
    ribs = 11

    def edge(angle, size):
        """The rim has a round lobe for each rib."""
        lobe = 1 - 0.09 * (1 - abs(math.sin(angle * ribs)) ** 0.6)
        return middle + math.cos(angle) * 45 * size * lobe, hinge - math.sin(angle) * 41 * size * lobe

    # The raised half: the outside shows as a thick rim, inside is mother of pearl.
    for i in range(ribs):
        angles = np.linspace(math.pi * i / ribs, math.pi * (i + 1) / ribs, 9)
        canvas.part(polygon([(middle, hinge)] + [edge(a, 1) for a in angles]), SHELL, roundness=1.8, detail=0.1 * np.sin(distance * 60), base=0.55)
    inside = [edge(a, 0.87) for a in np.linspace(0, math.pi, 120)]
    sheen = 0.13 * np.cos(around * ribs * 2) + 0.55 * (distance - 0.62) + 0.06 * np.sin(distance * 34 + around * 3)
    canvas.part(polygon(inside), NACRE, roundness=2.5, contrast=0.8, detail=sheen, base=0.5)
    for i in range(1, ribs):
        a = math.pi * i / ribs
        canvas.line([edge(a, 0.45), edge(a, 0.85)], NACRE[1], 0.7)

    # Mantle behind the pearl.
    frill = lambda y, wave, phase, x0, x1: [(x, y + wave * math.sin(x * 0.62 + phase)) for x in np.linspace(x0, x1, 40)]
    canvas.part(limb(frill(38, 1.5, 0, 11, 85), [6] + [8] * 38 + [6]), FLESH, roundness=1.8, base=0.3, detail=0.2 * np.sin(xs * 1.24))
    light_up(canvas, middle, 29, 30, (190, 250, 246), 0.5)

    pearl = np.hypot(xs - middle, ys - 30) < 11.6
    shade = np.hypot(xs - 44, ys - 25.5) / 17 + np.where((xs + ys) % 2, 0.03, -0.03)
    tones = ramp("#ffffff", "#e4fdf8", "#bdf1ee", "#93dde4", "#6fbdd8", "#6a98cf", "#9c9be0")  # Ends in violet light from the shell.
    canvas.pixels[pearl, :3] = tones[np.clip((shade * 6.2).round().astype(int), 0, 6)][pearl]
    canvas.pixels[pearl, 3] = 255
    canvas.part(oval(43, 24.5, 2.6, 2), PEARL[3:], roundness=1, edge=False, base=1)
    canvas.dot(54.5, 35.5, PEARL[3])
    canvas.dot(55.3, 34, PEARL[3])

    # Mantle in front, with glowing spots.
    front = canvas.part(limb(frill(44, 1.9, 1.4, 7, 89), [5] + [8.4] * 38 + [5]), FLESH, roundness=1.5, base=0.4, detail=0.22 * np.sin(xs * 1.24 + 1.4))
    for i, x in enumerate(np.linspace(11, 85, 19)):
        y = 44 + 1.9 * math.sin(x * 0.62 + 1.4) + (1.2 if i % 2 else -0.8)
        canvas.dot(x, y, GLOW[1], front)
        if i % 2:
            canvas.dot(x, y - 1, GLOW[2], front)

    # The lower half, with its outside towards us.
    for i in range(ribs):
        lines = []
        for side in (i / ribs, (i + 1) / ribs):
            start = -45 * math.cos(math.pi * side)
            lines.append([(middle + start * (1 - 0.5 * s ** 1.8), 48 + 15.5 * s) for s in np.linspace(0, 1, 8)])
        width = lines[1][0][0] - lines[0][0][0]
        top = [(lines[0][0][0] + width * t, 48 - 2.6 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 7)]
        bands = 0.12 * np.sin((ys + 0.03 * (xs - middle) ** 2 * 0.2) * 1.5) - 0.012 * (ys - 48)
        rib = canvas.part(polygon(lines[0][::-1] + top + lines[1]), SHELL, roundness=1.7, contrast=1.1, detail=bands, base=0.56)
        canvas.line([(x, y + 0.6) for x, y in top], SHELL[5], 0.9, rib)
    canvas.line([(63, 47), (61, 51), (64, 54), (62, 58)], SHELL[0], 0.8)  # An old crack.
    canvas.line([(61, 51), (58, 53)], SHELL[0], 0.7)
    for x, y, size in ((22, 56, 2.2), (26, 59, 1.7), (18.5, 52.5, 1.5), (74, 55, 2), (70.5, 58.5, 1.5)):
        barnacle(canvas, x, y, size)
    small_coral(canvas, 13, 63, 12, random)
    small_coral(canvas, 84, 63, 14, random)
    upper = np.zeros((64, 96), bool)
    upper[:26] = True
    grow_moss(canvas, random, 22, 6, upper)
    return canvas.picture(OUTLINE)


def guardian(random, flip=False):
    """A keeper of the temple, half fish, in old stone. A bronze trident and a lamp are the only things not of stone."""
    canvas = Canvas(50, 82)
    ys, xs = np.mgrid[0:82, 0:50]
    grain = 0.05 * np.sin(xs * 2.1 + ys * 1.3) + 0.04 * np.sin(xs * 0.9 - ys * 2.3)
    stone = lambda shape, shades=STONE, **more: canvas.part(shape, shades, **{"roundness": 1.4, "detail": grain, "base": 0.52, **more})

    # Pedestal: two steps and a carved band.
    stone(polygon([(3, 77), (47, 77), (47, 82), (3, 82)]), roundness=1)
    stone(polygon([(7, 69), (43, 69), (43, 77), (7, 77)]), roundness=1.2, base=0.42)
    stone(polygon([(5, 67), (45, 67), (45, 70), (5, 70)]), roundness=0.8, base=0.62)
    for x in range(11, 42, 7):
        canvas.line([(x, 72), (x + 2, 74.5), (x + 4, 72)], GLOW[0], 0.8)
        canvas.dot(x + 2, 72.4, GLOW[1])
    for x, y in ((14, 79), (33, 80), (24, 78)):
        canvas.line([(x, y - 2), (x + 1, y), (x - 1, y + 2)], STONE[0], 0.7)

    # Hair, behind everything.
    for side in (-1, 1):
        for start, end in ((3, 10), (2, 7)):
            stone(limb([(23 + side * start, 13), (23 + side * (end - 1), 20), (23 + side * end, 28), (23 + side * (end - 1.5), 33)], [4, 3.6, 3, 1.4]), FAR_STONE, roundness=1)

    # Tail, in one loop over the pedestal, with a wide fin.
    fin = lambda points: stone(polygon(points), roundness=1.1, detail=0.16 * np.sin((xs + ys * 0.4) * 2.4), base=0.55)
    fin([(9, 58), (1, 53), (2, 46), (6, 50), (11, 56)])
    fin([(9, 58), (8, 49), (13, 43), (14, 50), (12, 58)])
    scales = 0.17 * np.sin(xs * 1.55 + np.where(ys // 2 % 2, math.pi / 2, 0)) + 0.1 * np.sin(ys * 1.57)
    tail = stone(limb([(23, 42), (27, 49), (28, 56), (22, 62), (14, 63), (10, 57)], [13, 13, 11, 8.6, 6, 3.4]), roundness=2.4, contrast=1.3, detail=scales)
    canvas.line([(18.5, 46), (22, 51), (23.4, 56), (19, 60.5)], STONE[4], 1.2, tail)
    fin([(33, 50), (39, 53), (38, 60), (32, 57)])

    # Body.
    stone(limb([(23, 38), (23, 42)], [9.6, 11.6]), roundness=1.6)
    stone(limb([(16.5, 28), (29.5, 28)], [8, 8]), roundness=1.6)
    stone(limb([(23, 29), (23, 38)], [15, 9.6]), roundness=2)
    for y in (34.5, 37.5):
        canvas.line([(20.5, y), (22.5, y + 0.6)], STONE[1], 0.7)
        canvas.line([(23.8, y + 0.6), (25.6, y)], STONE[1], 0.7)
    canvas.line([(23, 33), (23, 40)], STONE[1], 0.7)
    # A shell on the chest, with a stone that still glows.
    for i in range(5):
        a, b = math.radians(200 + i * 28), math.radians(228 + i * 28)
        stone(polygon([(23, 33.5), (23 + math.cos(a) * 8, 33.5 + math.sin(a) * 8), (23 + math.cos((a + b) / 2) * 8.8, 33.5 + math.sin((a + b) / 2) * 8.8), (23 + math.cos(b) * 8, 33.5 + math.sin(b) * 8)]), BRONZE, roundness=0.9, detail=None)
    canvas.part(oval(23, 32.8, 2, 2), PEARL, roundness=0.8, edge=False)
    # Belt of plates.
    for x in (17.6, 28.4, 20.2, 25.8, 23):
        stone(polygon([(x - 2.6, 40.5), (x + 2.6, 40.5), (x + 2, 46), (x, 48), (x - 2, 46)]), roundness=1, base=0.56)
    canvas.line([(16.5, 40.6), (29.5, 40.6)], BRONZE[3], 1.4)
    canvas.dot(23, 40.6, GLOW[1])

    # Trident and the arm that holds it.
    canvas.line([(40, 9), (40, 67)], BRONZE[3], 1)
    canvas.line([(41, 9), (41, 67)], BRONZE[1], 1)
    for y in (22, 36, 50, 64):  # Bands.
        canvas.line([(39, y), (42, y)], BRONZE[4], 1)
    for x, top in ((35.5, 4), (40, 0.6), (44.5, 4)):
        canvas.part(polygon([(x, top), (x + 1.6, top + 4), (x + 0.8, 11), (x - 0.8, 11), (x - 1.6, top + 4)]), BRONZE, roundness=0.8, base=0.6)
    canvas.part(limb([(35.5, 10.5), (37, 13), (40, 13.6), (43, 13), (44.5, 10.5)], [2, 2.2, 2.6, 2.2, 2]), BRONZE, roundness=0.8)
    canvas.part(oval(40, 14.6, 1.8, 1.8), PEARL, roundness=0.7, edge=False)
    stone(limb([(31, 28), (36.5, 34), (39.6, 28)], [6, 5, 4.2]), base=0.5)
    canvas.part(limb([(37.6, 32.4), (39, 29.6)], [5.6, 5.2]), BRONZE, roundness=1)
    stone(oval(40, 26.6, 2.5, 2.3), roundness=0.9)
    canvas.line([(38.6, 26), (41.4, 26)], STONE[1], 0.6)
    # The other arm, with a lamp.
    stone(limb([(15, 28), (9.4, 34), (12, 39.6)], [6, 5, 4]), base=0.58)
    canvas.part(limb([(9.9, 35.6), (11.2, 38)], [5.4, 5]), BRONZE, roundness=1)
    for x in (31, 15):  # Shoulder plates.
        stone(oval(x, 26.4, 4.6, 3.8), roundness=1.4, base=0.62)
        canvas.line([(x - 3.6, 27.6), (x, 28.8), (x + 3.6, 27.6)], BRONZE[3], 0.9)

    # Head.
    stone(limb([(23, 20), (23, 25)], [5, 6]), roundness=1.2, base=0.36)
    for side in (-1, 1):  # Fins for ears.
        stone(polygon([(23 + side * 4, 13), (23 + side * 10, 9), (23 + side * 9, 13.5), (23 + side * 10, 17), (23 + side * 4, 17)]), roundness=0.9, detail=0.2 * np.sin(ys * 2.2), base=0.55)
    face = stone(limb([(23, 13.5), (23, 18.6)], [11, 7]), roundness=1.8, base=0.6)
    canvas.line([(19, 13.4), (22, 14.6)], STONE[0], 1.2, face)  # Brows, nose, mouth, beard.
    canvas.line([(27, 13.4), (24, 14.6)], STONE[0], 1.2, face)
    canvas.dot(20, 15, GLOW[2])
    canvas.dot(21, 15, GLOW[1])
    canvas.dot(25, 15, GLOW[1])
    canvas.dot(26, 15, GLOW[2])
    canvas.line([(23, 14.6), (23, 17.4)], STONE[5], 0.8)
    canvas.line([(21, 19), (25, 19)], STONE[0], 0.8)
    for x, length in ((20.2, 4), (22, 6.4), (24, 6.8), (25.8, 4.4)):
        stone(limb([(x, 20), (x + 0.4, 20 + length)], [2.4, 1.2]), roundness=0.7, base=0.6)
    canvas.part(polygon([(17.6, 11.4), (28.4, 11.4), (28, 8.4), (18, 8.4)]), BRONZE, roundness=0.8)
    for x, tall in ((18.4, 3.6), (20.7, 5.4), (23, 8), (25.3, 5.4), (27.6, 3.6)):  # A crown like coral.
        canvas.part(limb([(x, 9), (x + (x - 23) * 0.35, 9 - tall)], [2.2, 1.3]), BRONZE, roundness=0.7, base=0.6)
    canvas.dot(23, 10, GLOW[2])

    # Age: cracks, a lost piece, plants, shells.
    canvas.line([(27, 30), (29, 33), (27.4, 35), (29, 38)], STONE[0], 0.8)
    canvas.line([(12, 27), (14, 30)], STONE[0], 0.7)
    canvas.line([(27, 52), (30, 54), (29, 57)], STONE[0], 0.7)
    lower = ys > 24
    grow_moss(canvas, random, 24, 5, lower)
    barnacle(canvas, 32, 64.6, 2)
    barnacle(canvas, 35.4, 65.4, 1.5)
    small_coral(canvas, 43, 77, 9, random)
    light_up(canvas, 12, 42, 16, (150, 246, 240), 0.5)
    canvas.part(oval(12, 43, 4.2, 4.2), PEARL, roundness=1.8, contrast=1.3, edge=False, base=0.6)
    canvas.line([(8.2, 41), (12, 38.8), (15.8, 41)], BRONZE[3], 1)
    canvas.line([(9, 46.4), (12, 47.6), (15, 46.4)], BRONZE[2], 1)
    canvas.dot(10.6, 41.6, GLOW[2])
    image = canvas.picture(OUTLINE)
    return image.transpose(Image.FLIP_LEFT_RIGHT) if flip else image


def arch(random):
    """A wide opening in the back wall, with light from the sea behind it."""
    canvas = Canvas(78, 94)
    ys, xs = np.mgrid[0:94, 0:78]
    opening = (np.hypot(xs - 38.5, ys - 38) < 31) & (ys < 39) | (abs(xs - 38.5) < 31) & (ys >= 38)
    depth = np.hypot((xs - 38.5) / 31, np.minimum(ys - 44, 0) / 38)
    rays = 0.09 * np.sin((xs + ys * 0.45) * 0.42) + 0.05 * np.sin((xs - ys * 0.3) * 0.7)
    tones = ramp("#123f5c", "#1a5876", "#237592", "#3596ad", "#58b9c6", "#8fdcdc")
    level = np.clip(((1 - depth) * 0.9 + rays + 0.12) * 6, 0, 5)
    dither = np.where((xs + ys) % 2, 0.25, -0.25)
    canvas.pixels[opening, :3] = tones[np.clip((level + dither).round().astype(int), 0, 5)][opening]
    canvas.pixels[opening, 3] = 255
    for x, y in random.integers((10, 14), (68, 80), (14, 2)):  # Bubbles.
        canvas.dot(x, y, (190, 246, 240), opening)
    for x in (12, 20, 57, 64):  # Weed in front of the light.
        height = int(random.integers(14, 26))
        canvas.line([(x + 1.8 * math.sin(i * 0.5), 94 - i) for i in range(height)], (22, 74, 92), 1.6, opening)

    def stone(points, base):
        block = canvas.part(polygon(points), STONE, roundness=1.1, detail=0.06 * np.sin(xs * 2.3 + ys * 1.7), base=base)
        spots = np.argwhere(block)
        for y, x in spots[random.integers(0, len(spots), 2)]:
            canvas.dot(x, y, STONE[1])

    for side in (0, 68):
        for i, y in enumerate(range(40, 94, 9)):
            stone([(side + i % 2, y), (side + 9 + i % 2, y), (side + 9 + i % 2, y + 9), (side + i % 2, y + 9)], 0.44 + 0.08 * (i % 2))
    for i in range(12):
        a, b = math.radians(180 + i * 15), math.radians(195 + i * 15)
        ring = lambda angle, radius: (39 + math.cos(angle) * radius, 40 + math.sin(angle) * radius)
        stone([ring(a, 28), ring(a, 37.5), ring((a + b) / 2, 38.4), ring(b, 37.5), ring(b, 28)], 0.46 + 0.08 * (i % 2))
        x, y = ring((a + b) / 2, 33)
        if i % 2:
            canvas.dot(x, y, GLOW[1])
    stone([(33, 0), (45, 0), (43, 13), (35, 13)], 0.62)  # Keystone with an eye.
    canvas.part(oval(39, 6, 2.6, 2.4), PEARL, roundness=0.9, edge=False)
    grow_moss(canvas, random, 34, 7)
    return canvas.picture(OUTLINE)


def gate(random, flip):
    """The lit arch with a guardian in front of it."""
    image = arch(random)
    figure = guardian(random, flip)
    image.alpha_composite(figure, ((image.width - figure.width) // 2, image.height - figure.height))
    return image


if __name__ == "__main__":
    import sys
    r = np.random.default_rng(5)
    pictures = [giant_clam(r), gate(r, False), gate(r, True)]
    sheet = Image.new("RGBA", (sum(p.width + 6 for p in pictures), 98), (24, 40, 62, 255))
    x = 3
    for picture in pictures:
        sheet.alpha_composite(picture, (x, 96 - picture.height))
        x += picture.width + 6
    sheet.resize((sheet.width * 5, sheet.height * 5), Image.NEAREST).save(sys.argv[1])
