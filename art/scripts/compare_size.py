"""Shows a new monster next to monsters of the game, at the same scale, and prints how large they are drawn. Do this before drawing details.

usage: compare_size.py OUTPUT.png [--mine SHEET.png FRAMES] ID:FRAMES [ID:FRAMES ...]
Goblins: 26:16 27:16 28:16 29:3 111:20   harpy: 48:6
The game's pictures are only measured and shown here. They must never be put into a mod.
"""
import argparse
import glob
import os
import shutil
import subprocess
import tempfile

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
STEAM = os.environ.get("STEAMAPPS", "/mnt/d/Program Files (x86)/Steam/steamapps")


def unpack(numbers):
    folder = tempfile.mkdtemp(prefix="sizes")
    shutil.copytree(HERE + "/XnbReader", folder + "/reader")
    dotnet = os.path.expanduser("~/.dotnet")
    files = [f"{STEAM}/common/Terraria/Content/Images/NPC_{number}.xnb" for number in numbers]
    fna = glob.glob(STEAM + "/common/tModLoader/Libraries/FNA/*/FNA.dll")[0]
    environment = dict(os.environ, DOTNET_ROOT=dotnet, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    subprocess.run([dotnet + "/dotnet", "run", f"-p:FnaPath={fna}", "--", folder, *files], cwd=folder + "/reader", env=environment, check=True)
    pictures = {}
    for path in glob.glob(folder + "/*.rgba"):
        _, number, width, height = os.path.basename(path)[:-5].split("_")
        with open(path, "rb") as file:
            pictures[number] = Image.frombytes("RGBA", (int(width), int(height)), file.read())
    shutil.rmtree(folder)
    return pictures


def measure(name, sheet, frames):
    height = sheet.height // frames
    pictures = [sheet.crop((0, i * height, sheet.width, (i + 1) * height)) for i in range(frames)]
    boxes = [box for box in (picture.getbbox() for picture in pictures) if box]
    widths, heights = [b[2] - b[0] for b in boxes], [b[3] - b[1] for b in boxes]
    print(f"{name:8} {frames:2} frames, drawn {min(widths)}-{max(widths)} wide, {min(heights)}-{max(heights)} high")
    return pictures[0].crop(boxes[0])


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("output")
    parser.add_argument("vanilla", nargs="+")
    parser.add_argument("--mine", nargs=2)
    options = parser.parse_args()
    wanted = dict(item.split(":") for item in options.vanilla)
    sheets = unpack(wanted)
    shown = [measure(number, sheets[number], int(frames)) for number, frames in wanted.items()]
    if options.mine:
        shown.append(measure("mine", Image.open(options.mine[0]).convert("RGBA"), int(options.mine[1])))
    row = Image.new("RGBA", (sum(p.width + 10 for p in shown), max(p.height for p in shown) + 10), (86, 120, 168, 255))
    x = 5
    for picture in shown:
        row.alpha_composite(picture, (x, row.height - 5 - picture.height))
        x += picture.width + 10
    row.resize((row.width * 3, row.height * 3), Image.NEAREST).save(options.output)


if __name__ == "__main__":
    main()
