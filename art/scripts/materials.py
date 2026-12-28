"""Blocks and walls of the island. One picture pixel is two pixels in the game; a block is 8 x 8 picture pixels."""
import numpy as np

BLOCK = 8
PATTERN = 96  # Pixels before a texture repeats.

# Five shades each, from the darkest (outline) to the brightest (top edge).
MATERIALS = {
    "sand": dict(shades=["#7a5836", "#b98f57", "#d9b676", "#ecd095", "#fbe9b7"], stones=0, grain=0.55),
    "dirt": dict(shades=["#3d2620", "#5e3b2d", "#7b5140", "#946653", "#ab7d66"], stones=120, grain=0.35),
    "jade": dict(shades=["#14292d", "#254549", "#355f60", "#4b7d79", "#74a698"], stones=210, grain=0.18),
    "reef": dict(shades=["#2f1a3a", "#54305c", "#7a4678", "#a0628f", "#d08fae"], stones=170, grain=0.3),
    "abyss": dict(shades=["#0b0f26", "#171d43", "#242c5e", "#35407c", "#5567a8"], stones=120, grain=0.12),
    "granite": dict(shades=["#1f2430", "#3a4250", "#525c6c", "#707c8c", "#a3afb8"], stones=130, grain=0.2),
    "snow": dict(shades=["#7f9cc4", "#b4cbe4", "#d2e2f1", "#e8f2fb", "#ffffff"], stones=0, grain=0.2),
    "road": dict(shades=["#4a3c38", "#77655a", "#94826f", "#b19f88", "#d2c2a6"], stones=230, grain=0.2),
    "brick": dict(shades=["#0d1a2c", "#1e3650", "#2e5069", "#437085", "#79a9b0"], stones=-1, grain=0.12),
}
# What grows on the open sides of a block.
COATS = {
    "dirt": ["#1f5a31", "#2f8a3e", "#58b64c", "#a3dc62"],
    "jade": ["#0d5a55", "#14918a", "#2fcab0", "#a2f7d2"],
    "reef": ["#8e2f63", "#d4517f", "#ff8a97", "#ffc9b8"],
    "abyss": ["#143d6b", "#1c6fa3", "#35b5d6", "#a8f4f2"],
}


def rgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)], float)


def noise(size, cell, seed):
    """Smooth noise from 0 to 1 that repeats at the borders."""
    random = np.random.default_rng(seed)
    n = size // cell
    grid = random.random((n, n))
    t = np.arange(size) / cell
    i = t.astype(int) % n
    f = t - np.floor(t)
    f = f * f * (3 - 2 * f)
    j = (i + 1) % n
    rows = grid[i] * (1 - f)[:, None] + grid[j] * f[:, None]
    return rows[:, i] * (1 - f) + rows[:, j] * f


def stones(count, seed):
    """Cells that look like fitted stones: brightness from 0 to 1, darkest in the gaps, lit from the top left."""
    random = np.random.default_rng(seed)
    centers = random.random((count, 2)) * PATTERN
    tone = random.random(count)
    y, x = np.mgrid[0:PATTERN, 0:PATTERN]
    distances = []
    for cy, cx in centers:
        dy = np.abs(y - cy)
        dx = np.abs(x - cx)
        distances.append(np.hypot(np.minimum(dy, PATTERN - dy) * 1.25, np.minimum(dx, PATTERN - dx)))
    distances = np.array(distances)
    order = np.argsort(distances, axis=0)
    first, second = (np.take_along_axis(distances, order[i:i + 1], 0)[0] for i in (0, 1))
    nearest = order[0]
    gap = second - first
    side = ((y - centers[nearest, 0] + PATTERN / 2) % PATTERN - PATTERN / 2) + ((x - centers[nearest, 1] + PATTERN / 2) % PATTERN - PATTERN / 2)
    value = 0.45 + 0.22 * (tone[nearest] - 0.5) - side * 0.035
    return np.where(gap < 1.1, 0.08, np.clip(value, 0.2, 0.95))


def bricks():
    y, x = np.mgrid[0:PATTERN, 0:PATTERN]
    row = y // 8
    shifted = x + (row % 2) * 8
    value = 0.45 + 0.12 * np.sin(row * 7.3 + (shifted // 16) * 4.1)
    value = np.where(y % 8 == 1, value + 0.2, value)
    return np.where((y % 8 == 0) | (shifted % 16 == 0), 0.08, value)


def texture(name, seed=1):
    """The inside of a material as a repeating RGB picture."""
    material = MATERIALS[name]
    shades = np.array([rgb(c) for c in material["shades"]])
    base = bricks() if material["stones"] < 0 else stones(material["stones"], seed) if material["stones"] else 0.35 + 0.3 * noise(PATTERN, 16, seed)
    value = base + material["grain"] * (np.random.default_rng(seed + 9).random((PATTERN, PATTERN)) - 0.5) * 0.6 + 0.16 * (noise(PATTERN, 24, seed + 3) - 0.5)
    index = np.clip((value * 4.4).round().astype(int), 0, 3)
    return shades[index]


def paint_blocks(kind, names, seed=1):
    """Paints a map of blocks. `kind` holds an index in `names`, or -1 for no block. Returns RGB and a mask."""
    height, width = kind.shape
    solid = np.kron(kind >= 0, np.ones((BLOCK, BLOCK), bool))
    pixels = np.zeros((height * BLOCK, width * BLOCK, 3))
    big = np.kron(kind, np.ones((BLOCK, BLOCK), int))
    ys, xs = np.mgrid[0:height * BLOCK, 0:width * BLOCK]
    # Materials reach into each other instead of meeting at a straight line.
    wobble = noise(PATTERN, 6, seed + 20)
    jx = np.clip(xs + ((wobble[ys % PATTERN, xs % PATTERN] - 0.5) * 11).astype(int), 0, width * BLOCK - 1)
    jy = np.clip(ys + ((wobble[xs % PATTERN, ys % PATTERN] - 0.5) * 11).astype(int), 0, height * BLOCK - 1)
    mixed = np.where(big[jy, jx] >= 0, big[jy, jx], big)

    # Round off the corners and make the edge uneven, one pixel at most.
    pad = np.pad(solid, 1, mode="edge")
    neighbours = sum(pad[1 + a:pad.shape[0] - 1 + a, 1 + b:pad.shape[1] - 1 + b].astype(int) for a in (-1, 0, 1) for b in (-1, 0, 1)) - 1
    rough = np.random.default_rng(seed + 5).random(solid.shape)
    solid &= ~((neighbours <= 3) | ((neighbours <= 5) & (rough < 0.22)))

    depth = np.full(solid.shape, 9)
    from_top = np.full(solid.shape, 99)
    rest, column = solid.copy(), solid.copy()
    for i in range(9):
        p = np.pad(rest, 1, mode="edge")
        inner = rest & p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:]
        depth[rest & ~inner] = i
        rest = inner
        upper = column & np.vstack([column[:1], column[:-1]])
        from_top[column & ~upper] = i
        column = upper

    for index, name in enumerate(names):
        here = mixed == index
        shades = [rgb(c) for c in MATERIALS[name]["shades"]]
        inside = texture(name, seed + index)[ys % PATTERN, xs % PATTERN]
        fade = np.clip(1.08 - depth * 0.035, 0.76, 1.1)[..., None]  # Deep inside is calmer and darker.
        color = inside * fade
        color[depth == 1] = color[depth == 1] * 0.35 + shades[3] * 0.65
        color[from_top == 1] = shades[4]
        color[depth == 0] = shades[0]
        if name in COATS:
            coat = [rgb(c) for c in COATS[name]]
            length = (2 + 4.5 * noise(PATTERN, 4, seed + 40 + index)[0, xs % PATTERN] + 1.5 * (rough[0] > 0.6)[None, :]).astype(int)
            for i, tone in ((0, 2), (1, 3), (2, 2), (3, 1), (4, 1), (5, 0), (6, 0), (7, 0)):
                color[(from_top == i) & (i < length)] = coat[tone]
        pixels[here] = color[here]
    return pixels, solid


def paint_walls(kind, names, seed=50):
    """The background behind caves: the same materials, darker and with less contrast."""
    height, width = kind.shape
    ys, xs = np.mgrid[0:height * BLOCK, 0:width * BLOCK]
    big = np.kron(kind, np.ones((BLOCK, BLOCK), int))
    wobble = noise(PATTERN, 8, seed)
    jx = np.clip(xs + ((wobble[ys % PATTERN, xs % PATTERN] - 0.5) * 22).astype(int), 0, width * BLOCK - 1)
    jy = np.clip(ys + ((wobble[xs % PATTERN, ys % PATTERN] - 0.5) * 22).astype(int), 0, height * BLOCK - 1)
    big = big[jy, jx]
    pixels = np.zeros((height * BLOCK, width * BLOCK, 3))
    for index, name in enumerate(names):
        inside = texture(name, seed + index)[(ys // 1) % PATTERN, xs % PATTERN]
        mean = inside.mean((0, 1))
        here = big == index
        pixels[here] = ((inside - mean) * 0.6 + mean)[here] * 0.5
    return pixels
