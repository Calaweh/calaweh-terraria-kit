"""Turns simple shapes into shaded pixel art: every part gets a round surface, light from the top left, a few colours and a dark edge of its own hue."""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SCALE = 4  # Shapes are drawn larger and then reduced, so that edges are smooth.
BRIGHTEST_EDGE = 90  # No channel of an outer line is brighter.
LIGHT = np.array([-0.55, -0.83])


def ramp(*colors):
    return np.array([[int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in colors], float)


class Canvas:
    """With a `zoom` below 1 everything is drawn smaller, but lines and dots stay at least one pixel."""

    def __init__(self, width, height, zoom=1.0):
        self.width, self.height, self.zoom = width, height, zoom
        self.pixels = np.zeros((height, width, 4))
        self.edges = np.zeros((height, width, 3))  # The dark tone of the part that is seen at each pixel.
        self.next = np.zeros((height, width, 3))  # Its next lighter tone.
        self.is_edge = np.zeros((height, width), bool)

    def mask(self, draw_shape):
        size = self.width * SCALE, self.height * SCALE
        image = Image.new("L", size if self.zoom == 1 else (round(size[0] / self.zoom), round(size[1] / self.zoom)))
        draw_shape(ImageDraw.Draw(image))
        return image if self.zoom == 1 else image.resize(size, Image.BOX)

    def grid(self):
        """The y and x of every pixel, in the units of the shapes."""
        ys, xs = np.mgrid[0:self.height, 0:self.width]
        return ys / self.zoom, xs / self.zoom

    def part(self, draw_shape, colors, roundness=1.6, contrast=1.0, detail=None, edge=True, base=0.5):
        """`colors` go from the edge colour to the brightest. `detail` is added to the brightness before colours are chosen."""
        large = self.mask(draw_shape)
        small = np.array(large.resize((self.width, self.height), Image.BOX), float) / 255
        inside = small > 0.45
        if not inside.any():
            return inside
        soft = np.array(large.filter(ImageFilter.GaussianBlur(roundness * SCALE)).resize((self.width, self.height), Image.BOX), float) / 255
        slope_y, slope_x = np.gradient(soft)
        brightness = base - (slope_x * LIGHT[0] + slope_y * LIGHT[1]) * -2.6 * contrast * -1
        if detail is not None:
            brightness = brightness + detail
        steps = len(colors) - 1
        index = np.clip((brightness * steps).round().astype(int), 0, steps - 1) + 1
        if edge:
            p = np.pad(inside, 1)
            border = inside & ~(p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:])
            index[border & (brightness < 0.62)] = 0
        self.pixels[inside, :3] = colors[index][inside]
        self.pixels[inside, 3] = 255
        self.edges[inside], self.next[inside], self.is_edge[inside] = colors[0], colors[1], index[inside] == 0
        return inside

    def line(self, points, color, width=1, within=None):
        large = self.mask(lambda d: d.line([(x * SCALE, y * SCALE) for x, y in points], fill=255, width=int(max(width, 0.8 / self.zoom) * SCALE), joint="curve"))
        small = np.array(large.resize((self.width, self.height), Image.BOX), float) / 255 > 0.42
        if within is not None:
            small &= within
        self.pixels[small, :3] = color
        self.pixels[small, 3] = 255
        self.own(small, color)

    def dot(self, x, y, color, within=None):
        x, y = int(round(x * self.zoom)), int(round(y * self.zoom))
        if 0 <= x < self.width and 0 <= y < self.height and (within is None or within[y, x]):
            self.pixels[y, x] = [*color, 255]
            self.own((y, x), color)

    def own(self, where, color):
        """A line or a dot of one colour: its edge is the same colour, but dark."""
        self.edges[where], self.next[where], self.is_edge[where] = np.array(color, float) * 0.35, color, False

    def stamp(self, x, y, pattern, colors, edge):
        """A small map, pixel by pixel, with its upper left corner here. A letter is a colour, a dot is empty. For faces, where every pixel counts."""
        rows = pattern.strip("\n").split("\n")
        cells = {(y + j, x + i): letter for j, row in enumerate(rows) for i, letter in enumerate(row) if letter != "."}
        inner = edge * 0.95
        for b, a in cells:
            for near in ((b + 1, a), (b - 1, a), (b, a + 1), (b, a - 1)):
                if near not in cells and 0 <= near[0] < self.height and 0 <= near[1] < self.width and self.pixels[near][3] > 0:
                    self.pixels[near][:3], self.edges[near], self.is_edge[near] = inner, edge, False
        for where, letter in cells.items():
            if 0 <= where[0] < self.height and 0 <= where[1] < self.width:
                self.pixels[where] = [*colors[letter], 255]
                self.edges[where], self.next[where], self.is_edge[where] = edge, colors[letter], False

    def soft_picture(self):
        """Closes the drawing like the monsters of the game: the line around each part is a dark tone of its own colour, one pixel wide, and lighter inside the figure."""
        pixels = self.pixels.copy()
        solid = pixels[..., 3] > 0
        p = np.pad(solid, 1)
        rim = solid & ~(p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:])
        pixels[rim & self.is_edge, :3] = self.next[rim & self.is_edge]  # Otherwise the line would be two pixels wide.
        inner = self.is_edge & ~rim
        pixels[inner, :3] = self.edges[inner] * 0.7 + self.next[inner] * 0.3
        height, width = solid.shape
        for y, x in np.argwhere(~solid):
            near = [self.edges[b, a] for b, a in ((y + 1, x), (y, x + 1), (y, x - 1), (y - 1, x)) if 0 <= b < height and 0 <= a < width and solid[b, a]]
            if near:
                tone = np.mean(near, axis=0)
                pixels[y, x] = [*tone * min(1, BRIGHTEST_EDGE / tone.max()), 255]  # Also bright things have a dark edge.
        return Image.fromarray(pixels.astype(np.uint8))

    def picture(self, outline):
        """Closes the drawing with a dark line of one pixel around it."""
        pixels = self.pixels.copy()
        solid = pixels[..., 3] > 0
        p = np.pad(solid, 1)
        near = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & ~solid
        pixels[near] = [*outline, 255]
        return Image.fromarray(pixels.astype(np.uint8))


def polygon(points):
    return lambda d: d.polygon([(x * SCALE, y * SCALE) for x, y in points], fill=255)


def limb(points, widths):
    """A chain of round pieces that gets thinner."""
    def draw(d):
        for (a, b), (wa, wb) in zip(zip(points, points[1:]), zip(widths, widths[1:])):
            steps = 14
            for i in range(steps + 1):
                t = i / steps
                x, y, r = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, (wa + (wb - wa) * t) / 2
                d.ellipse([(x - r) * SCALE, (y - r) * SCALE, (x + r) * SCALE, (y + r) * SCALE], fill=255)
    return draw


def oval(x, y, rx, ry):
    return lambda d: d.ellipse([(x - rx) * SCALE, (y - ry) * SCALE, (x + rx) * SCALE, (y + ry) * SCALE], fill=255)
