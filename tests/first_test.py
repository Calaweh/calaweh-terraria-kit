"""How long does the first visitor of a world wait that does not exist yet (T7)? It is made while they wait, on a server that is ready for it.

usage: first_test.py WORK_FOLDER [--world W.wld] [--port 18430]
"""
import argparse
import os
import shutil
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import MAIN_WORLD, Bot, Server, wait_for
from perf_gate import check, results

MODS = ["PathKit", "PerfKit", "PlaceKit", "SubworldLibrary", "WorldKit", "WorldTravel"]
WORLDS = {"the island": 0, "the coast with five villages": 2}  # Their numbers, in the order of the names.
READY = 12  # Seconds until the next world server has started and has compiled what it needs.


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18430)
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)  # With the worlds of the last time.
    server = Server(options.work, options.world, options.port, MODS, {})
    try:
        bot = Bot(server.port, "First")

        def trip(target):
            old, start = bot.world, time.time()
            bot.travel(target)
            arrived = wait_for(lambda: bot.gone or bot.ready and bot.world not in (None, old), 30) and not bot.gone
            return time.time() - start if arrived else 30

        for name, number in WORLDS.items():
            time.sleep(READY)
            check("T7", f"first visitor of {name}", trip(number), 2, "s")
            trip(MAIN_WORLD)
    finally:
        server.stop()
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
