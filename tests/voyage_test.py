"""Sails from the wide lands to the next map and back. Usage: voyage_test.py WORK --world FILE.wld

Requirements: docs/requirements/LONG_WORLD.md, LW6 and LW7. The probe (tests/probes/VillageProbe) compares what was saved with what is there again.
"""
import argparse
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

LONGEST = 120  # Seconds for one map.
LANDS, NEXT = 1, 4  # Their numbers among the worlds: the far lands come after all others.


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world", required=True)
    parser.add_argument("--port", type=int, default=18480)
    parser.add_argument("--parts", type=int, default=2, help="worlds beside each other on one map")
    parser.add_argument("--once", action="store_true", help="only make the first map, to measure large ones")
    options = parser.parse_args()
    folder = os.path.abspath(f"{options.work}/gate-{options.port}-out")
    for old in (folder, f"{options.work}/gate-{options.port}"):
        shutil.rmtree(old, ignore_errors=True)
    os.makedirs(folder)
    seeds = {}
    errors = 0

    def sail(parts, voyages, world=None):
        """One server with these settings. `voyages` are pairs of a map and how often somebody has been there. Without `world` it goes on with what was saved."""
        server = Server(options.work, world, options.port, ["PerfKit", "BigWorld", "SubworldLibrary", "WorldKit", "PathKit", "PlaceKit", "WorldTravel", "VillageProbe"],
                        {"WorldTravel_WorldTravelConfig": {"PartsOfWideLands": parts}}, variables={"VOYAGE": folder})
        try:
            ann = Bot(server.port, "Ann")
            ann.interval = 1e6
            last = None
            for number, visit in voyages:
                left = f"{folder}/saved-{last}.txt"
                if last is not None and os.path.exists(left):
                    os.remove(left)
                ann.travel(LANDS if number == 0 else NEXT)
                answer = f"{folder}/visit-{number}-{visit}.txt"
                wait_for(lambda: os.path.exists(answer) or "Fatal Error" in server.output(), LONGEST * max(1, parts / 3))
                if not os.path.exists(answer):
                    check("LW6", f"no answer from map {number}, visit {visit}", 1, 0, "")
                    break
                with open(answer) as file:
                    for line in file:
                        kind, *rest = line.rstrip("\n").split("\t")
                        if kind == "check":
                            check(rest[0], f"map {number}, visit {visit}: {rest[1]}", float(rest[2]), float(rest[3]), "")
                        elif kind == "seeds":
                            seeds[number] = set(rest[0].split())
                        else:
                            print("     ", *rest)
                if last is not None:  # It must be saved before anybody comes back.
                    check("LW7", f"map {last} was not saved after leaving", not wait_for(lambda: os.path.exists(left), 60), 0, "")
                last = number
            return server.output().count("Exception")
        finally:
            server.stop()

    try:
        if options.once:
            errors = sail(options.parts, [(0, 1)], options.world)
        else:
            errors = sail(options.parts, [(0, 1), (1, 1), (0, 2), (1, 2)], options.world)
            # Other settings are for new maps. Those that were saved stay as they are.
            errors += sail(options.parts + 1, [(0, 3)])
            check("LW6", "parts that both maps have", len(seeds.get(0, {0}) & seeds.get(1, {0})), 0, "")
    finally:
        shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)  # The worlds are large, and they lie in memory.
    check("LW7", "errors on the server", errors, 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
