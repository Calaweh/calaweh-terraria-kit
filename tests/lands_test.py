"""Villages in all kinds of land (I6-I8, I18-I20 of docs/requirements/REALMS.md): spread evenly, each one different, and everything in reach.

usage: lands_test.py WORK_FOLDER --world WORLD.wld [--port 18460] [--keep FOLDER]
"""
import argparse
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

LONGEST = 240  # Seconds.
LANDS = 1  # Its number among the worlds, in the order of their names.


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world", required=True)
    parser.add_argument("--port", type=int, default=18460)
    parser.add_argument("--keep", help="folder for the report and the tiles, to draw the villages")
    options = parser.parse_args()
    folder = options.keep or f"{options.work}/gate-{options.port}-out"
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    os.environ["LANDS"] = folder
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    server = Server(options.work, options.world, options.port, ["PerfKit", "BigWorld", "SubworldLibrary", "WorldKit", "PathKit", "PlaceKit", "WorldTravel", "VillageProbe"], {})
    report = folder + "/report.txt"
    try:
        ann = Bot(server.port, "Ann")
        ann.interval = 1e6
        ann.travel(LANDS)
        wait_for(lambda: os.path.exists(report) or "Fatal Error" in server.output(), LONGEST)
        output = server.output()
    finally:
        server.stop()
        shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)  # The worlds are large, and they lie in memory.
    if not os.path.exists(report):
        print("\n".join(line for line in output.splitlines() if "rror" in line or "xception" in line)[-2000:])
        check("I20", "no answer from the lands", 1, 0, "")
        return 1
    with open(report) as file:
        for line in file:
            kind, *rest = line.rstrip("\n").split("\t")
            if kind == "check":
                requirement, what, value, limit, unit = rest
                check(requirement, what, float(value), float(limit), unit)
            else:
                print("     ", *rest)
    check("I20", "errors on the server", output.count("Exception"), 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
