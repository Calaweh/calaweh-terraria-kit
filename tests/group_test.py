"""Monsters that appear separately on a real server: do they find each other, attack in time and change their logic?

usage: group_test.py WORK_FOLDER [--world W.wld] [--port 18730]
Goblins of MonsterKit and monsters of another mod (tests/probes/MonsterProbe/Patrol.cs) appear one by one. The player keeps running.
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


class Log:
    def __init__(self, path):
        self.path = path

    def lines(self):
        with open(self.path) as file:
            return [line.split() for line in file.read().split("\n")[:-1]]

    def now(self):
        """The logic of each living monster: {slot: (name, logic)}."""
        logic = {}
        for _, what, slot, name, *rest in self.lines():
            if what == "gone":
                logic.pop(slot, None)
            elif what == "logic":
                logic[slot] = name, rest[0]
            else:
                logic.setdefault(slot, (name, "Own")) if what == "order" else None
        return logic

    def logic_of(self, *names):
        return sorted(logic for name, logic in self.now().values() if name in names)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18730)
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    path = os.path.abspath(f"{options.work}/tactics-{options.port}.txt")
    open(path, "w").close()
    os.environ["TACTICS"] = path
    log = Log(path)
    server = Server(options.work, options.world, options.port, ["PathKit", "PerfKit", "MonsterKit", "MonsterProbe"], {})

    def tell(request, *lines):
        with open(server.probe + request + ".part", "w") as file:
            file.write("\n".join(lines))
        os.rename(server.probe + request + ".part", server.probe + request)
        wait_for(lambda: not os.path.exists(server.probe + request), 5)

    def becomes(requirement, what, names, logic, seconds):
        start = time.time()
        done = wait_for(lambda: log.logic_of(*names) == sorted(logic), seconds)
        print(f"      {what}: {' '.join(log.logic_of(*names))} after {time.time() - start:.1f} s")
        check(requirement, what + " (0 = as expected)", 0 if done else 1, 0, "")

    goblins = ("GoblinMage", "GoblinMarksman", "GoblinGlider", "Hireling")
    try:
        bot = Bot(options.port, "Runner")
        time.sleep(1)
        tell(".spawn", "GoblinMage -600 -20")
        time.sleep(1.5)
        becomes("F15", "one goblin alone", goblins, ["Own"], 1)
        tell(".spawn", "GoblinMage -500 -20")
        tell(".spawn", "GoblinMarksman -450 -20")
        tell(".spawn", "GoblinGlider -400 -200")
        tell(".spawn", "Hireling -350 -200")  # From another mod.
        becomes("F15", "five that meet, one from another mod, are a team", goblins, ["Team"] * 5, 8)

        formed = int(log.lines()[-1][0])
        end = time.time() + 20
        while time.time() < end:  # Runs back and forth all the time, about as fast as with boots.
            for bot.speed in (22, -22):
                time.sleep(1.2)
        bot.speed = 0
        running = [line for line in log.lines() if int(line[0]) > formed]
        strikes = defaultdict(set)
        warned, unwarned = {}, 0
        for tick, what, slot, _, *rest in running:
            if what != "order":
                continue
            if rest[0] == "Strike":
                strikes[int(tick)].add(slot)
                unwarned += slot in warned and int(tick) - warned[slot] < WARNING
            warned.pop(slot, None)
            if rest[0] == "Windup":
                warned[slot] = int(tick)
        times = sorted(strikes)
        waits = [b - a for a, b in zip([formed] + times, times)]
        print("      strikes while the player runs: " + ", ".join(f"{(t - formed) / 60:.1f} s ({len(strikes[t])})" for t in times))
        check("F16", "joint strikes missing in 20 s of running", max(0, 3 - sum(len(s) > 1 for s in strikes.values())), 0, "")
        check("F16", "longest time without a strike", max(waits, default=9999), 480, "updates")  # Of the game: no matter how fast the computer is.
        check("F16", "strikes without a whole warning", unwarned, 0, "")

        tell(".slay", "GoblinMage")
        tell(".slay", "GoblinMarksman")
        becomes("F15", "three left are still a team", goblins, ["Team"] * 3, 4)
        tell(".slay", "GoblinMage")
        tell(".slay", "Hireling")
        becomes("F15", "the last glider flies by brain", goblins, ["Brain"], 4)
        tell(".slay", "GoblinGlider")

        tell(".spawn", "Guard -200 -20", "Guard 200 -20", "Drone 0 -200")
        becomes("F15", "a team that MonsterKit does not know", ("Guard", "Drone"), ["Team"] * 3, 5)
        tell(".slay", "Guard", "Guard", "Drone")
        time.sleep(0.5)
        tell(".spawn", *[f"Drone {n * 30} -200" for n in range(8)])
        becomes("F15", "eight drones", ("Drone",), ["Flock"] * 8, 5)
        tell(".slay", *["Drone"] * 8)
        time.sleep(0.5)
        tell(".spawn", *[f"{'GoblinMage' if n % 2 else 'GoblinMarksman'} {n * 40 - 240} -20" for n in range(12)])
        becomes("F15", "a crowd of twelve", goblins, ["Directed"] * 12, 8)
        crowd = len(log.lines())
        time.sleep(15)
        attacked = {line[2] for line in log.lines()[crowd:] if line[1] == "order" and line[4] == "Strike"}
        print(f"      {len(attacked)} of the crowd attacked in 15 s")
        check("F15", "of the crowd without a turn in 15 s, more than half", max(0, 6 - len(attacked)), 0, "")
        check("F15", "errors in the server log", server.output().count("Exception"), 0, "")
    finally:
        server.stop()
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
