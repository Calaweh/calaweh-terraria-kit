"""Draws the placeholder pictures of the boat. usage: draw_boat.py WORLDTRAVEL_FOLDER"""
import sys

from PIL import Image, ImageDraw

OUTLINE, HULL, HULL_LIGHT, HULL_DARK = (58, 32, 20), (150, 92, 48), (190, 126, 70), (108, 62, 34)
SAIL, SAIL_SHADE, FLAG, ROPE = (240, 234, 214), (206, 196, 170), (190, 48, 44), (120, 100, 70)


def boat():
    """48 x 32 pixels, shown twice as large, like everything in the game."""
    image = Image.new("RGBA", (48, 32))
    draw = ImageDraw.Draw(image)
    draw.line([(23, 1), (23, 22)], fill=OUTLINE)
    draw.line([(24, 1), (24, 22)], fill=HULL_LIGHT)
    draw.polygon([(25, 1), (32, 2), (25, 4)], fill=FLAG)
    draw.polygon([(26, 5), (40, 18), (26, 19)], fill=SAIL, outline=OUTLINE)
    draw.line([(27, 17), (37, 17)], fill=SAIL_SHADE)
    draw.line([(27, 12), (32, 12)], fill=SAIL_SHADE)
    draw.polygon([(21, 6), (10, 18), (21, 19)], fill=SAIL, outline=OUTLINE)
    draw.line([(13, 17), (20, 17)], fill=SAIL_SHADE)
    draw.line([(23, 3), (3, 20)], fill=ROPE)
    draw.polygon([(1, 20), (46, 20), (40, 31), (8, 31)], fill=HULL, outline=OUTLINE)
    draw.line([(3, 21), (44, 21)], fill=HULL_LIGHT)
    draw.line([(4, 22), (43, 22)], fill=HULL_LIGHT)
    draw.line([(5, 25), (42, 25)], fill=HULL_DARK)
    draw.line([(7, 28), (40, 28)], fill=HULL_DARK)
    draw.line([(9, 30), (39, 30)], fill=HULL_DARK)
    return image


def main():
    folder = sys.argv[1] + "/Boats/"
    small = boat()
    large = small.resize((96, 64), Image.NEAREST)
    sheet = Image.new("RGBA", (6 * 18, 4 * 18))
    for i in range(6):
        for j in range(4):
            sheet.paste(large.crop((i * 16, j * 16, i * 16 + 16, j * 16 + 16)), (i * 18, j * 18))
    sheet.save(folder + "BoatTile.png")
    icon = small.crop((0, 0, 48, 32)).resize((24, 16), Image.NEAREST).resize((48, 32), Image.NEAREST)
    icon.save(folder + "Boat.png")


if __name__ == "__main__":
    main()
