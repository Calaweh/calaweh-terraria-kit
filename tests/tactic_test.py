"""Joint attacks on a real server: do all goblins get ready, warn and strike in the same update?

usage: tactic_test.py WORK_FOLDER NAME MEMBERS [--world W.wld] [--port 18700] [--seconds 25]
For example: tactic_test.py work GoblinRaid 5
"""
import argparse
import os
import shutil
import sys
import time
from collections import defaultdict

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server
from perf_gate import check, results


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("name")
    parser.add_argument("members", type=int)
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18700)
    parser.add_argument("--seconds", type=int, default=25)
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    log = os.path.abspath(f"{options.work}/tactics-{options.port}.txt")
    open(log, "w").close()
    os.environ["TACTICS"] = log
    server = Server(options.work, options.world, options.port, ["PerfKit", "MonsterKit", "MonsterProbe"], {})
    try:
        bot = Bot(options.port, "Target")
        time.sleep(1)
        server.command(f"monsters {options.name} 1")
        time.sleep(options.seconds)
    finally:
        server.stop()

    strikes, warnings, shots, places = defaultdict(list), defaultdict(int), defaultdict(int), {}
    gone = []
    for line in open(log):
        tick, what, slot, name, *rest = line.split()
        if what == "shot":
            shots[int(tick)] += 1
        elif what == "gone":
            gone.append((int(tick), int(rest[0])))
            print("      " + line.strip())
        elif rest[0] == "Windup":
            warnings[int(tick)] += 1
            places[int(tick), slot] = (name, int(rest[1]), int(rest[2]))
        elif rest[0] == "Strike":
            strikes[int(tick)].append(name)
    first = min(strikes, default=None)
    warned = [strike - max((w for w in warnings if w < strike), default=strike) for strike in strikes]
    print(f"      {options.name}: strikes at " + ", ".join(f"{t} ({len(n)} goblins, {shots[t]} shots)" for t, n in sorted(strikes.items())))
    print("      places when all were ready: " + ", ".join(f"{n} {x:+d} {y:+d}" for (t, _), (n, x, y) in sorted(places.items()) if t == min(warnings)) if warnings else "      nobody got ready")
    check("F13", "joint strikes missing", max(0, 2 - len(strikes)), 0, "")
    check("F13", "goblins that did not take part in the first strike", options.members - len(strikes.get(first, [])), 0, "")
    check("F13", "strikes in which someone came later", sum(len(n) < options.members - sum(g < t for g, _ in gone) for t, n in strikes.items()), 0, "")
    check("F13", "goblins that disappeared although nobody killed them", sum(health > 0 for _, health in gone), 0, "")
    check("F13", "strikes with less than half a second of warning", sum(w < 30 for w in warned), 0, "")
    check("F13", "errors in the server log", server.output().count("Exception"), 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
