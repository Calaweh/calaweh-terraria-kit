"""Finding the way on a real server: monsters of MonsterKit hunt a player on a cliff. Only a rope leads there.
The same for zombies and the Guide, with the switches on and off.

usage: way_test.py WORK_FOLDER [--world W.wld] [--port 18740]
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
    parser.add_argument("--port", type=int, default=18740)
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    path = os.path.abspath(f"{options.work}/ways-{options.port}.txt")
    if os.path.exists(path):
        os.remove(path)
    os.environ["WAYS"] = path
    server = Server(options.work, options.world, options.port, ["PathKit", "PerfKit", "MonsterKit", "MonsterProbe"], {})
    try:
        bot = Bot(options.port, "Climber")
        done = wait_for(lambda: os.path.exists(path) or bot.gone, 60) and not bot.gone
        errors = server.output().count("Exception")
    finally:
        server.stop()
    answers = {}
    if done:
        with open(path) as file:
            for line in file:
                print("      " + line.rstrip())
                if not line.startswith("#"):
                    name, *numbers = line.split()
                    answers[name] = [float(number) for number in numbers]
    check("Y8", "tests without an answer", 7 - len(answers), 0, "")
    if len(answers) == 7:
        for name in ("one", "hundred"):
            count, there, seconds, *_ = answers[name]
            check("Y8", f"{name}: monsters that do not get up the rope to the player", count - there, 0, "")
        check("Y3", "ways that a hundred hunters of one player need", answers["hundred"][7], 3, "")
        check("Y9", "finding ways for a hundred, average", answers["hundred"][4], 1, "ms")
        check("Y9", "finding ways for a hundred, slowest 1%", answers["hundred"][5], 3, "ms")
        check("Y11", "the Guide does not go home over the rope", 1 - answers["guide"][1], 0, "")
        check("Y11", "with the switch off, the Guide still climbs", answers["guide-off"][1], 0, "")
        check("Y12", "zombies that do not get up the rope to the player", 10 - answers["zombies"][1], 1, "")
        check("Y12", "with the switch off, zombies still climb", answers["zombies-off"][1], 0, "")
        check("Y7", "without the rope, a monster that does not know that it is blocked", 1 - answers["cut"][8], 0, "")
    check("Y8", "errors in the server log", errors, 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
