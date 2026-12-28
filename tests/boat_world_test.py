"""New worlds must have a boat on both sides, and the island a pier and treasure.

usage: boat_world_test.py WORK_FOLDER [--port 18500] [--seeds a b c] [--size 1] [--pictures FOLDER]
Pictures need the scratch mod MapShot.
"""
import argparse
import glob
import os
import re
import shutil
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

MODS = ["PathKit", "PerfKit", "BigWorld", "MonsterKit", "SubworldLibrary", "PlaceKit", "WorldKit", "WorldTravel"]


def new_log_lines(work, since):
    """What all servers logged, because every world has its own server."""
    lines = []
    for path in glob.glob(f"{work}/tml-run/tModLoader-Logs/server*.log"):
        if os.path.getmtime(path) >= since:
            with open(path, errors="replace") as file:
                lines += [line.split("[WorldTravel]: ")[1].strip() for line in file if "[WorldTravel]: " in line]
    return lines


def picture(server, suffix, target):
    from PIL import Image
    request = server.probe + suffix
    open(request + ".map", "w").close()
    if wait_for(lambda: os.path.exists(request + ".mapdone"), 40):
        with open(request + ".mapdone") as file:
            answer = file.read()
        size = re.search(r"size (\d+) (\d+)", answer)
        if not size:
            print("      no picture: " + answer[:300])
            return
        with open(request + ".rgb", "rb") as file:
            Image.frombytes("RGB", (int(size[1]), int(size[2])), file.read()).save(target)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18500)
    parser.add_argument("--seeds", nargs="+", default=["boat1", "boat2"])
    parser.add_argument("--size", type=int, default=1, help="1 small, 2 medium, 3 large (made bigger by BigWorld)")
    parser.add_argument("--pictures")
    options = parser.parse_args()
    for i, seed in enumerate(options.seeds):
        port = options.port + i
        shutil.rmtree(f"{options.work}/gate-{port}", ignore_errors=True)
        time.sleep(2)  # The servers of the previous world are still closing their logs.
        since = time.time() - 1
        server = Server(options.work, None, port, MODS + (["MapShot"] if options.pictures else []), {}, options.size, seed)
        try:
            print(f"      seed {seed}: world ready after {time.time() - since:.0f} s")
            bot = Bot(port, "Sailor")
            home = bot.world
            bot.travel(0)
            wait_for(lambda: bot.ready and bot.world and bot.world != home or bot.gone, 60)
            check("B2", f"seed {seed}: player did not reach the island", bot.gone or not bot.world or bot.world == home, 0, "")
            time.sleep(1)
            lines = [line for line in new_log_lines(options.work, since) if "Boat on" in line or "Island" in line]
            print("      " + "; ".join(lines))
            check("B1", f"seed {seed}: seas without a boat", 2 - sum("built at" in line for line in lines if "Boat on" in line), 0, "")
            check("B2", f"seed {seed}: island without a pier", not any("pier built" in line for line in lines), 0, "")
            check("B2", f"seed {seed}: chests missing", 6 - min([int(re.search(r"(\d+) chests", line)[1]) for line in lines if "chests" in line] or [0]), 0, "")
            if options.pictures:
                picture(server, "-other", f"{options.pictures}/island-{seed}.png")
                picture(server, "", f"{options.pictures}/main-{seed}.png")
        finally:
            server.stop()
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
