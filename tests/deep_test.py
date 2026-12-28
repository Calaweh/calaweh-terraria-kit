"""The town that is one building over a mine, on a real server: can everybody live, walk and dig there?

A probe (tests/probes/VillageProbe/DeepTown.cs) looks at the new world, sends everybody to bed and back to work, and lets the miners dig.
usage: deep_test.py WORK_FOLDER [--world W.wld] [--port 18390] [--look] [--part economy]     with --look, only what is known at once; economy: two days of wages, meals and taxes; cycle: thirty days of work without players; ruin: half of the city wall is blown up
"""
import argparse
import os
import re
import shutil
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results
from village_test import MODS, log_lines

TOWN = 3  # Its number among the worlds, in the order of their names.


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18390)
    parser.add_argument("--world", help="a small world that has been opened before")
    parser.add_argument("--look", action="store_true")
    parser.add_argument("--part", choices=("spawns", "economy", "cycle", "ruin"), help="only this part")
    options = parser.parse_args()
    if options.part:
        os.environ["VILLAGE_PART"] = options.part
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    folder = os.path.abspath(f"{options.work}/villages-{options.port}")
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    os.environ.update(VILLAGES=folder, VILLAGE_WORLD="deep")
    answer = f"{folder}/{'first' if options.look else 'report'}.txt"
    since = time.time() - 1
    server = Server(options.work, options.world, options.port, MODS, {})
    try:
        bot = Bot(server.port, "Visitor")
        bot.interval = 20
        bot.travel(TOWN)
        arrived = wait_for(lambda: os.path.exists(answer) or bot.gone, 200) and not bot.gone
        errors = server.output().replace("Exception normal", "").count("Exception")
    finally:
        server.stop()
    check("O1", "no answer from the deep town", not arrived, 0, "")
    lines = log_lines(options.work, options.port, since)
    print("      " + "\n      ".join(lines))
    check("O1", "things without a place", sum(int(re.search(r"\d+", line)[0]) for line in lines if line.startswith("without a place")), 0, "")
    check("O1", "no pier", sum("FAILED" in line for line in lines), 0, "")
    if os.path.exists(answer):
        with open(answer) as file:
            for number, what, value in (line.rstrip("\n").split("\t") for line in file):
                if number == "info":
                    print(f"      {what}: {value}")
                else:
                    check(number, what, float(value), 0, "")
    check("O1", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
