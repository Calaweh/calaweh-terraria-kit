"""The town wall that lets arrows out and nothing in, and background walls against monsters, with the rules of the real game.

A probe (tests/probes/WallProbe) builds walls high over the ground, shoots at them and pushes monsters against them.
usage: wall_test.py WORK_FOLDER [--world W.wld] [--port 18520]
"""
import argparse
import os
import re
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

USED = "3 rows of stairs + full"  # What the wall of the town is made of.


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18520)
    parser.add_argument("--world", help="a small world that has been opened before")
    options = parser.parse_args()
    folder = os.path.abspath(f"{options.work}/walls")
    for old in (folder, f"{options.work}/gate-{options.port}"):
        shutil.rmtree(old, ignore_errors=True)
    os.makedirs(folder)
    os.environ["WALLS"] = folder
    answer = folder + "/report.txt"
    server = Server(options.work, options.world, options.port, ["WallProbe"], {})
    try:
        bot = Bot(server.port, "Visitor")
        bot.interval = 1e6
        arrived = wait_for(lambda: os.path.exists(answer) or bot.gone, 120) and not bot.gone
    finally:
        server.stop()
    check("O16", "no answer from the walls", not arrived, 0, "")
    if arrived:
        with open(answer) as file:
            rows = [line.rstrip("\n").split("\t") for line in file]
        errors = [row[1] for row in rows if row[0] == "error"]
        print("".join(f"      {error}\n" for error in errors), end="")
        check("O16", "errors while the walls were measured", len(errors), 0, "")
        if errors:
            return 1
        stairs = next(row for row in rows if row[:3] == ["stairs", "3", "1"])
        out = [float(value) for value in stairs[4].split()]
        check("O15", "straight arrows that stay in the wall", 1 - out[len(out) // 2], 0.25, "")
        check("O16", "arrows that come in", max(float(row[6]) for row in rows if row[0] == "stairs"), 0, "")
        check("O16", "other shots that come in", max(float(row[5]) for row in rows if row[0] == "shots"), 0, "")
        came = next(row[3] for row in rows if row[:3] == ["monsters", USED, "to the left"])
        check("O16", "monsters that come in", sum(int(n) for n in re.findall(r":(\d+)/", came)), 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
