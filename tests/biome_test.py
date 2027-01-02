"""Biomes on a real server: recognised as in the game, and everything that hangs on them (BI1-BI20 of docs/requirements/BIOMES.md).

The probe (tests/probes/BiomeProbe) adds biomes of its own and writes down what is wrong.
usage: biome_test.py WORK_FOLDER --world W.wld [--port 18930]
"""
import argparse
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

REQUIREMENTS = ("BI1", "BI2", "BI3", "BI4", "BI8", "BI9", "BI12", "BI13", "BI15", "BI16", "BI18", "BI20")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world", required=True)
    parser.add_argument("--port", type=int, default=18930)
    options = parser.parse_args()
    folder = f"{options.work}/gate-{options.port}"
    shutil.rmtree(folder, ignore_errors=True)
    path = os.path.abspath(f"{options.work}/biome-{options.port}.txt")
    if os.path.exists(path):
        os.remove(path)
    server = Server(options.work, options.world, options.port, ["BiomeKit", "BiomeProbe"], {}, variables={"BIOME_RESULT": path})
    try:
        bot = Bot(options.port, "Ann")
        wait_for(lambda: os.path.exists(path) or bot.gone, 120)
        output = server.output()
    finally:
        server.stop()
    lines = []
    if os.path.exists(path):
        with open(path) as file:
            lines = file.read().splitlines()
    for line in lines:
        if line.startswith("#"):
            print("      " + line[1:])
            continue
        requirement, what, value, limit, unit = line.split("|")
        check(requirement, what, float(value), float(limit), unit)
    for requirement in REQUIREMENTS:
        check(requirement, "was not checked", int(not any(line.startswith(requirement + "|") for line in lines)), 0, "")
    check("BI1", "errors in the server log", sum(output.count(word) for word in ("Exception", "Object reference")), 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
