"""Writes the pictures of the villages that the game does not have: windmill sails, stalls, a fountain, a well, nets and so on.

Everything else in the villages is built from the game's own blocks. New pictures follow the game: two screen pixels for each picture pixel,
light from the upper left, few shades, a dark line of the same colour family around the shape.

usage: village_export.py WORLDTRAVEL_FOLDER
"""
import math
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import village as v
import village_props as props
from fountain import FRAMES, fountain
from export import decoration_sheet, save
from materials import rgb
from sprites_export import SPRITES


def boat_frame(random):
    """A boat that is not finished yet, for the harbour."""
    d = v.Drawing(62, 34)
    colors = v.ramp(v.WOOD)
    for x in range(4, 58):
        t = (x - 31) / 27
        low, high = 25 - 7 * abs(t) ** 2.4, 11 - 5 * abs(t) ** 2
        for y in range(int(high), int(low)):
            row = (y - int(high)) // 4
            if x < 34 or row >= 2 or x % 6 < 2:  # Half of the boards are still missing.
                tone = 4 if (y - int(high)) % 4 == 0 else 1 if x % 13 == row * 4 % 13 else 3 if x < 34 or row >= 2 else 2
                d.pixels[y, x] = [*colors[tone], 255]
    for x in (14, 44):
        d.beam(x, 24, 3, 10, v.WOOD)
        d.beam(x - 4, 31, 11, 3, v.WOOD)
    return d.picture()


def log_pile(random):
    d = v.Drawing(38, 24)
    ys, xs = np.mgrid[0:24, 0:38]
    for x, y in ((7, 18), (18, 18), (29, 18), (12, 10), (23, 10), (18, 3)):
        r = np.hypot(xs - x, ys - y - 0.5)
        d.fill(r < 5.2, rgb("#5b4231"))
        d.fill(r < 4, rgb("#d8b078"))
        d.fill((r < 2.8) & (r > 1.9), rgb("#a87c4c"))
        d.fill(r < 0.8, rgb("#8a5f38"))
    return d.picture()


def field(random):
    image = Image.new("RGBA", (18, 17))
    for x in (0, 5, 9):
        image.alpha_composite(v.wheat(random).crop((0, 0, 9, 17)), (x, 0))
    return image


def stalls():
    cloth = [("#d8453a", "#f8ecd4"), ("#3f7fb8", "#f8ecd4"), ("#e0a030", "#fff4d4"), ("#6a9a4a", "#f8ecd4")]
    return [v.stall(np.random.default_rng(300 + i), colors) for i, colors in enumerate(cloth)]


def bell(random):
    d = v.Drawing(22, 24)
    ys, xs = np.mgrid[0:24, 0:22]
    d.beam(3, 0, 16, 3, v.WOOD)
    shape = (ys > 3) & (ys < 20) & (np.abs(xs - 10.5) < 4 + np.clip(ys - 6, 0, 15) * 0.4)
    d.fill(shape, rgb("#d89c34"))
    d.fill(shape & (xs < 9), rgb("#ffe08a"))
    d.fill(shape & (xs > 13), rgb("#96601e"))
    d.fill(shape & (ys == 17), rgb("#96601e"))
    d.fill(d.area(9, 20, 3, 3), rgb("#6a4018"))
    return d.picture()


def clock_face():
    d = v.Drawing(40, 40)
    ys, xs = np.mgrid[0:40, 0:40]
    r = np.hypot(xs - 19.5, ys - 19.5)
    for size, color in ((18.5, "#5a3a2c"), (17, "#e8b84c"), (14.5, "#fff6dc")):
        d.fill(r < size, rgb(color))
    d.fill((r < 14.5) & (xs + ys > 45), rgb("#ecdcb8"))
    for i in range(12):
        a = i * math.pi / 6
        d.fill(d.area(int(19.5 + 12 * math.sin(a)), int(19.5 - 12 * math.cos(a)), 1 if i % 3 else 2, 2), rgb("#5a3a2c"))
    for a, length, w in ((-1.05, 7, 2), (0.9, 11, 1)):
        for t in np.linspace(0, length, 40):
            d.fill(d.area(int(19.5 + t * math.sin(a)), int(19.5 - t * math.cos(a)), w, w), rgb("#2a1b24"))
    return d.picture()


def sails(d, middle, turn):
    """Four sails around a hub. `turn` in degrees."""
    yy, xx = np.mgrid[0:d.pixels.shape[0], 0:d.pixels.shape[1]]
    for angle in np.deg2rad([turn, turn + 90, turn + 180, turn + 270]):
        along = (xx - middle) * math.cos(angle) + (yy - middle) * math.sin(angle)
        across = -(xx - middle) * math.sin(angle) + (yy - middle) * math.cos(angle)
        cloth = (along > 16) & (along < 88) & (across > 1) & (across < 17)
        d.fill(cloth, np.where((((along // 9).astype(int)) % 2 == 0)[..., None], rgb("#f4ead0"), rgb("#e4d4b0")))
        d.fill(cloth & ((along % 9 < 1.1) | (across > 15.6) | (np.abs(across - 9) < 0.6)), rgb("#956843"))
        arm = (along > 0) & (along < 90) & (np.abs(across) < 1.8)
        d.fill(arm, rgb("#6f4932"))
        d.fill(arm & (across < -0.8), rgb("#bd8f5c"))
    hub = np.hypot(xx - middle, yy - middle)
    for size, color in ((6, "#4d3026"), (4, "#956843"), (1.5, "#f0d080")):
        d.fill(hub < size, rgb(color))


def turning_sails(frames=12, size=190):
    """A quarter turn, six pictures in a row. The same numbers are in WindmillSails."""
    sheet = Image.new("RGBA", (size * 6, size * 2))
    for i in range(frames):
        d = v.Drawing(size, size)
        sails(d, size // 2, i * 90 / frames)
        sheet.paste(d.picture(), (i % 6 * size, i // 6 * size))
    return sheet


def things():
    """name -> (width, height in blocks, hanging, pictures). The same sizes are in VillageThings.cs."""
    r = np.random.default_rng(21)
    return {
        "Hive": (2, 3, False, [v.hive(r)]),
        "Well": (5, 5, False, [v.well(r)]),
        "NetRack": (5, 4, False, [v.net_rack(r)]),
        "Cart": (4, 3, False, [v.cart(r)]),
        "Wheat": (2, 3, False, [field(r) for _ in range(4)]),
        "Cabbages": (2, 1, False, [v.cabbages(r)]),
        "BoatFrame": (8, 5, False, [boat_frame(r)]),
        "LogPile": (5, 3, False, [log_pile(r)]),
        "Stall": (6, 5, False, stalls()),
        "Bell": (3, 3, True, [bell(r)]),
        "ClockFace": (5, 5, True, [clock_face()]),
        "NoticeBoard": (3, 3, False, [props.notice_board()]),
        "StoreSign": (2, 2, True, [props.store_sign()]),
        "Trestle": (3, 3, False, [props.trestle()]),
        "ToolRack": (3, 2, True, [props.tool_rack()]),
    }


def main():
    folder = os.path.join(sys.argv[1], "Villages/Art")
    for name, (width, height, hanging, pictures) in things().items():
        if os.path.exists(os.path.join(SPRITES, "villages", name + ".png")):
            continue  # Drawn by hand by now.
        save(decoration_sheet(width, height, hanging, pictures), f"{folder}/Village{name}.png")
        print(f"{name} {width} {height} {len(pictures)}")
    frames = [decoration_sheet(9, 6, False, [fountain(i)]) for i in range(FRAMES)]
    running = Image.new("RGBA", (frames[0].width, frames[0].height * FRAMES))  # Below each other, as the game wants it.
    for i, frame in enumerate(frames):
        running.paste(frame, (0, i * frame.height))
    save(running, f"{folder}/VillageFountain.png")
    boxes = Image.new("RGBA", (5 * 9, 9))  # Not trimmed: the pieces have to meet.
    for i, piece in enumerate(props.hay_box()):
        boxes.paste(piece, (i * 9, 0))
    save(boxes, f"{folder}/VillageHayBox.png")
    save(turning_sails(), f"{folder}/Sails.png")
    save(props.trade_cart(), f"{folder}/TradeCart.png")


if __name__ == "__main__":
    main()
