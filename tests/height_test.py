"""Space and the underworld in our own worlds: water at the bottom, gravity at the top, zones and monsters.

Four worlds at the same time on real servers: the island, a map that is all cave, the same map as a world of another mod, and the main world.
In the last two the game's own rules must still work, which also shows that the measurements can see the difference.
usage: height_test.py WORK_FOLDER [--world W.wld] [--port 18500]
"""
import argparse
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

MODS = ["PathKit", "PerfKit", "MonsterKit", "SubworldLibrary", "PlaceKit", "WorldKit", "WorldTravel", "HeightProbe"]
WORLDS = {"Main": None, "Island": 0, "CaveWorld": 11, "PlainWorld": 12}  # The worlds of WorldTravel come first: 4, and 7 far lands.
HELL = {"Hellbat", "LavaSlime", "FireImp", "Demon", "VoodooDemon", "BoneSerpentHead", "Lavabat", "RedDevil"}
SKY = {"Harpy", "WyvernHead"}
CAVE = {"Skeleton", "CaveBat", "BlackSlime", "GiantWormHead", "MotherSlime", "UndeadMiner", "Salamander", "GiantShelly", "Crawdad"}


def read(path):
    values = {}
    with open(path) as file:
        for line in file:
            name, *rest = line.split()
            values[name] = {n: int(c) for n, c in (r.rsplit(":", 1) for r in rest)} if name.endswith("monsters") else [float(v) for v in rest]
    return values


def share(monsters, kinds):
    return sum(count for name, count in monsters.items() if any(name.endswith(kind) for kind in kinds))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18500)
    parser.add_argument("--world", help="a small world that has been opened before")
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    folder = os.path.abspath(f"{options.work}/height-{options.port}")
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    os.environ["HEIGHT"] = folder
    server = Server(options.work, options.world, options.port, MODS, {})
    try:
        bots = {}
        for name, number in WORLDS.items():
            bots[name] = Bot(server.port, name)
            bots[name].interval = 1e6  # The probe moves the players.
            if number is not None:
                bots[name].travel(number)
        wait_for(lambda: all(os.path.exists(f"{folder}/{name}.txt") for name in WORLDS), 150)
        found = {name: read(f"{folder}/{name}.txt") for name in WORLDS if os.path.exists(f"{folder}/{name}.txt")}
        errors = server.output().replace("Exception normal", "").count("Exception")  # "Normal" is a player who has just left.
    finally:
        server.stop()
    check("W4", "worlds that did not answer", len(WORLDS) - len(found), 0, "")
    if len(found) < len(WORLDS):
        return 1

    lost = {name: 100 * (1 - w["water-after"][0] / w["water-before"][0]) for name, w in found.items()}
    for name, world in found.items():
        print(f"      {name}: water lost at the bottom {lost[name]:.0f}%, in the middle {100 * (1 - world['water-after'][1] / world['water-before'][1]):.0f}%; "
              f"gravity at the top: player {world['player-top'][0]:.2f}, monster {world['monster-top'][0]:.2f}")
        for place in ("top", "bottom"):
            print(f"        {place}: " + ", ".join(f"{n} {c}" for n, c in list(world[place + "-monsters"].items())[:9]))

    for name, gravity in (("Island", 1), ("CaveWorld", 0.5)):
        world = found[name]
        check("W1", name + ": water lost at the bottom", lost[name], 2, "%")
        check("W1", name + ": counts as underworld", world["bottom-zones"][1], 0, "")
        check("W1", name + ": monsters from hell", share(world["bottom-monsters"], HELL), 0, "")
        for who in ("player", "monster"):
            for place in ("top", "ground"):
                value = world[f"{who}-{place}"][0]
                check("W2" if gravity == 1 else "W3", f"{name}: gravity of the {who} at the {place} is wrong by", abs(value - gravity), 0.02, "")
        check("W2", name + ": counts as space", world["top-zones"][0], 0, "")
        check("W2", name + ": monsters from the sky", share(world["top-monsters"], SKY), 0, "")
    cave = found["CaveWorld"]
    check("W3", "the top of an all-cave map counts as surface", cave["top-zones"][2], 0, "")
    check("W3", "no cave monsters at the top of an all-cave map", share(cave["top-monsters"], CAVE) == 0, 0, "")

    for name in ("Main", "PlainWorld"):  # A difference here would be a mistake too.
        world = found[name]
        check("W4", name + ": water at the bottom does not dry up any more", lost[name] < 50, 0, "")
        check("W4", name + ": gravity in space is no longer low", max(world["player-top"][0], world["monster-top"][0]), 0.5, "")
        if name != "Main":  # There, nothing appears above the place where the players start.
            check("W4", name + ": no monsters from the sky any more", share(world["top-monsters"], SKY) == 0, 0, "")
        check("W4", name + ": no monsters from hell any more", share(world["bottom-monsters"], HELL) == 0, 0, "")
    check("W4", "rules that were not found in the game", max(w["missing"][0] for w in found.values()), 0, "")
    check("W4", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
