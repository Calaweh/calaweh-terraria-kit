"""The coast with five villages on a real server: can everybody walk everywhere, does everybody have a bed and get there, and is it saved?

A probe (tests/probes/VillageProbe) looks at the new world, waits for a night, and looks again after a restart.
With --events it waits for an attack and a festival instead; the two can run at the same time.
With --renew the world is made anew on the second visit, as the command /renew does it.
usage: village_test.py WORK_FOLDER [--world W.wld] [--port 18360] [--events] [--look] [--renew]     with --look, only what is known at once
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

MODS = ["PathKit", "PlaceKit", "SubworldLibrary", "WorldKit", "WorldTravel", "ActionKit", "MonsterKit", "VillageProbe"]
COAST = 2  # Its number among the worlds, in the order of their names.


def log_lines(work, port, since):
    """What the builder wrote on this server. Others may run at the same time."""
    lines = []
    for path in glob.glob(f"{work}/tml-run/tModLoader-Logs/server*.log"):
        if os.path.getmtime(path) >= since:
            with open(path, errors="replace") as file:
                text = file.read()
            if f"/gate-{port}/" in text:
                lines += [line.split("Villages: ")[1].strip() for line in text.splitlines() if "[WorldTravel]: Villages: " in line]
    return lines


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18360)
    parser.add_argument("--world", help="a small world that has been opened before")
    parser.add_argument("--look", action="store_true")
    parser.add_argument("--events", action="store_true")
    parser.add_argument("--renew", action="store_true")
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    folder = os.path.abspath(f"{options.work}/villages-{options.port}")
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    os.environ["VILLAGES"] = folder
    os.environ["VILLAGE_EVENTS"] = str(int(options.events))
    os.environ["VILLAGE_RENEW"] = "0"
    restarts = not options.look and not options.events and not options.renew

    def visit(world, answer, seconds):
        since = time.time() - 1
        server = Server(options.work, world, options.port, MODS, {})
        try:
            bot = Bot(server.port, "Visitor")
            bot.interval = 20  # The probe moves the player; this only shows that it is still there.
            bot.travel(COAST)
            arrived = wait_for(lambda: os.path.exists(f"{folder}/{answer}.txt") or bot.gone, seconds) and not bot.gone
            check("U1", f"no answer from the coast ({answer})", not arrived, 0, "")
            return since, server.output().replace("Exception normal", "").count("Exception")
        finally:
            server.stop()

    since, errors = visit(options.world, "first" if options.look or options.renew else "report", 220)
    lines = log_lines(options.work, options.port, since)
    print("      " + "\n      ".join(lines))
    designs = [line for line in lines if line.startswith("house ")]
    check("U3", "houses that look like another one in their village", len(designs) - len(set(designs)), 0, "")
    check("U3", "fewer than 24 houses and a tree house", max(0, 24 - len(designs)), 0, "")
    check("U1", "things without a place", sum(int(re.search(r"\d+", line)[0]) for line in lines if line.startswith("without a place")), 0, "")
    check("U1", "no pier or no mine", sum("FAILED" in line for line in lines), 0, "")
    if restarts:
        errors += visit(None, "again", 90)[1]
    if options.renew:
        os.environ["VILLAGE_RENEW"] = "1"
        errors += visit(None, "renewed", 90)[1]
        os.environ["VILLAGE_RENEW"] = "0"
    answered = set()
    for name in ("first",) if options.look else ("renewed",) if options.renew else ("report", "again") if restarts else ("report",):
        if os.path.exists(f"{folder}/{name}.txt"):
            with open(f"{folder}/{name}.txt") as file:
                for number, what, value in (line.rstrip("\n").split("\t") for line in file):
                    if number == "info":
                        print(f"      {what}: {value}")
                    else:
                        answered.add(number)
                        check(number, what, float(value), 0, "")
    if not options.look:
        for number in ("C4",) if options.renew else ("U4", "U6", "U7", "LA11") if options.events else ("U4", "U5", "U6", "U8", "U9", "U10", "C2", "C3", "GA6"):
            check(number, "never looked at", number not in answered, 0, "")
    check("U1", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
