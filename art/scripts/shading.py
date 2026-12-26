"""Turns simple shapes into shaded pixel art: every part gets a round surface, light from the top left, a few colours and a dark edge of its own hue."""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SCALE = 4  # Shapes are drawn larger and then reduced, so that edges are smooth.
LIGHT = np.array([-0.55, -0.83])


def ramp(*colors):
    return np.array([[int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in colors], float)


class Canvas:
    """With a `zoom` below 1 everything is drawn smaller, but lines and dots stay at least one pixel."""

    def __init__(self, width, height, zoom=1.0):
        self.width, self.height, self.zoom = width, height, zoom
        self.pixels = np.zeros((height, width, 4))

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
        return inside

    def line(self, points, color, width=1, within=None):
        large = self.mask(lambda d: d.line([(x * SCALE, y * SCALE) for x, y in points], fill=255, width=int(max(width, 0.8 / self.zoom) * SCALE), joint="curve"))
        small = np.array(large.resize((self.width, self.height), Image.BOX), float) / 255 > 0.42
        if within is not None:
            small &= within
        self.pixels[small, :3] = color
        self.pixels[small, 3] = 255

    def dot(self, x, y, color, within=None):
        x, y = int(round(x * self.zoom)), int(round(y * self.zoom))
        if 0 <= x < self.width and 0 <= y < self.height and (within is None or within[y, x]):
            self.pixels[y, x] = [*color, 255]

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
