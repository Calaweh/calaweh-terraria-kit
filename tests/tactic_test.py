"""Joint attacks on a real server: do all goblins get ready, warn and strike in the same update?

usage: tactic_test.py WORK_FOLDER NAME MEMBERS [--world W.wld] [--port 18700] [--seconds 25] [--leave]
For example: tactic_test.py work GoblinRaid 5
With --leave, the player they aim at leaves during the warning. The other player must get a warning of their own.
"""
import argparse
import os
import shutil
import sys
import time
from collections import defaultdict

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results


WARNING = 45  # Updates; the usual Timing.Windup.
ROUND = 105  # A late one has to begin before the first ones end: 45 updates of warning and 60 or 70 of attack.


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("name")
    parser.add_argument("members", type=int)
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18700)
    parser.add_argument("--seconds", type=int, default=25)
    parser.add_argument("--leave", action="store_true")
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    log = os.path.abspath(f"{options.work}/tactics-{options.port}.txt")
    open(log, "w").close()
    os.environ["TACTICS"] = log
    server = Server(options.work, options.world, options.port, ["PathKit", "PerfKit", "MonsterKit", "MonsterProbe"], {})
    try:
        bots = [Bot(options.port, "Target" + str(n)) for n in range(2 if options.leave else 1)]
        time.sleep(1)
        server.command(f"monsters {options.name} 1")
        if options.leave:
            aimed = lambda: next((int(line.split()[-1]) for line in open(log) if " Windup " in line and line.endswith("\n")), None)
            wait_for(lambda: aimed() is not None, 30)
            time.sleep(0.4)  # Late, so that hardly anything of the warning is left.
            next(bot for bot in bots if bot.id == aimed()).leave()
            print(f"      player {aimed()} left during the warning")
        time.sleep(options.seconds)
    finally:
        server.stop()

    strikes, warnings, shots, places = defaultdict(list), defaultdict(int), defaultdict(int), {}
    gone, warned_by, unwarned, warned = [], {}, 0, []
    for line in open(log):
        tick, what, slot, name, *rest = line.split()
        if what == "order":
            role, player = rest[0], rest[3]
            if role == "Strike":
                since, about = warned_by.get(slot, (int(tick), player))
                warned.append(int(tick) - since)
                unwarned += about != player or int(tick) - since < WARNING
            warned_by.pop(slot, None)
            if role == "Windup":
                warned_by[slot] = int(tick), player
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
    first = min(strikes, default=0)
    # Who appears on the wrong side of the player has too far to go for the first round and joins it later, with a warning of their own.
    first_round = [name for tick, names in strikes.items() if tick < first + ROUND for name in names]
    print(f"      {options.name}: strikes at " + ", ".join(f"{t} ({len(n)} goblins, {shots[t]} shots)" for t, n in sorted(strikes.items())))
    print("      places when all were ready: " + ", ".join(f"{n} {x:+d} {y:+d}" for (t, _), (n, x, y) in sorted(places.items()) if t == min(warnings)) if warnings else "      nobody got ready")
    check("F13", "joint strikes missing", max(0, 2 - len(strikes)), 0, "")
    check("F14", "goblins that strike a player whom they did not warn", unwarned, 0, "")
    if options.leave:
        check("F14", "strikes at the player who stayed missing", 0 if strikes else 1, 0, "")
        check("F14", "errors in the server log", server.output().count("Exception"), 0, "")
        return 0 if all(results) else 1
    check("F13", "goblins that did not take part in the first round", options.members - len(first_round), 0, "")
    check("F13", "later strikes in which someone was missing", sum(len(n) < options.members - sum(g < t for g, _ in gone) for t, n in strikes.items() if t >= first + ROUND), 0, "")
    check("F13", "goblins that disappeared although nobody killed them", sum(health > 0 for _, health in gone), 0, "")
    check("F13", "goblins that struck with less than half a second of warning", sum(w < 30 for w in warned), 0, "")
    check("F13", "errors in the server log", server.output().count("Exception"), 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
