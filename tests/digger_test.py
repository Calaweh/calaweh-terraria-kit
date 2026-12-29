"""The goblin that digs, on a real server: it reaches players in closed rooms beside, below and above it, and strikes them.

usage: digger_test.py WORK_FOLDER [--world W.wld] [--port 18870]
"""
import argparse
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18870)
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    path = os.path.abspath(f"{options.work}/digger-{options.port}.txt")
    if os.path.exists(path):
        os.remove(path)
    server = Server(options.work, options.world, options.port, ["PathKit", "ActionKit", "MonsterKit", "DiggerProbe"], {}, variables={"DIGGER_RESULT": path})
    lines = []
    try:
        bots = [Bot(options.port, "Hidden" + str(n)) for n in range(3)]
        for bot in bots:
            bot.interval = 20  # The probe moves them.
        if wait_for(lambda: os.path.exists(path) or any(bot.gone for bot in bots), 80) and os.path.exists(path):
            with open(path) as file:
                lines = [line.split("|") for line in file.read().splitlines()]
        errors = server.output().count("Exception")
    finally:
        server.stop()
    check("F17", "answers missing", 6 - len(lines), 0, "")
    for name, *rest in lines:
        if name == "items":
            check("F17", "items on the ground", int(rest[0]), 0, "")
            continue
        if name == "modes":
            normal, expert, master = map(int, rest)
            print(f"      life of a goblin: {normal}, expert {expert}, master {master}")
            check("GA2", "our monsters are not stronger in harder worlds", int(not normal < expert < master), 0, "")
            continue
        if name == "only":
            check("GA4", "a move cannot depend on a condition of the game", 1 - int(rest[0]), 0, "")
            continue
        there, seconds, dug, struck, bricks, alive, where = rest
        print(f"      {name}: there after {seconds} s; {where}")
        check("F17", f"{name}: did not dig to the player", 1 - int(there), 0, "")
        check("F17", f"{name}: found a way without digging", 1 - int(dug), 0, "")
        check("F17", f"{name}: did not strike", 1 - int(struck), 0, "")
        check("F17", f"{name}: broken bricks", int(bricks), 0, "")
        check("F17", f"{name}: disappeared", 1 - int(alive), 0, "")
    check("F17", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
