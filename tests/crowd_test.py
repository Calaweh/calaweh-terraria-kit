"""CrowdKit on a real server: 5000 goblins hunt a player. Speed, traffic, hits, and the change to real monsters and back.

usage: crowd_test.py WORK_FOLDER [--world W.wld] [--port 18850]
"""
import argparse
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

REQUIREMENTS = ("X1", "X2", "X6", "X7", "X8", "X9")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18850)
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    path = os.path.abspath(f"{options.work}/crowd-{options.port}.txt")
    if os.path.exists(path):
        os.remove(path)
    server = Server(options.work, options.world, options.port, ["PathKit", "CrowdKit", "CrowdProbe"], {}, variables={"CROWD_RESULT": path})
    try:
        bot = Bot(options.port, "Hunted")
        bot.interval = 20  # The probe moves the player; this only shows that it is still there.
        done = wait_for(lambda: os.path.exists(path) or bot.gone, 70) and not bot.gone
        errors = server.output().count("Exception")
    finally:
        server.stop()
    lines = []
    if done:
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
    check("X8", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
