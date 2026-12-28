"""ClassKit on real servers: classes, talents, meters and bonds of several players, in the main world and on the island.

The classes come from another mod (tests/probes/ClassProbe). The players send what a real game would send, and the test looks at
what the server works out from that and what it passes on. The part that only the computer of a player does is checked inside the server.
usage: class_test.py WORK_FOLDER [--world W.wld] [--port 18300]
"""
import argparse
import glob
import json
import os
import shutil
import struct
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import MAIN_WORLD, Bot, Server, wait_for
from perf_gate import check, results

MODS = ["PathKit", "PerfKit", "MonsterKit", "SubworldLibrary", "PlaceKit", "WorldKit", "WorldTravel", "ClassKit", "ClassProbe"]
CHOICES, RELEASE, TRIGGER = range(3)
FAR = 200  # Tiles; more than BondRange.


class Hero(Bot):
    """Sends and understands the packets of ClassKit."""

    def __init__(self, port, name):
        self.heard = []  # (kind, player, rest)
        self.offset = 0
        super().__init__(port, name)

    def handle_mod_packet(self, body):
        if self.mods and self.mods[body[0]] == "ClassKit":
            self.heard.append((body[1], body[2], body[3:]))
        else:
            super().handle_mod_packet(body)

    def say(self, kind, rest):
        packet = bytes([self.mods.index("ClassKit"), kind, self.id]) + rest
        self.send(250, packet)
        return len(packet) + 3

    def choose(self, *lists):
        return self.say(CHOICES, b"".join(bytes([len(perks)] + [perk for perk in perks]) for perks in lists))

    def report_position(self):
        while not self.gone:
            time.sleep(self.interval)
            if self.ready:
                try:
                    self.send(13, bytes([self.id, 0, 0, 0, 0, 0]) + struct.pack("<ff", (self.spawn[0] + self.offset) * 16, self.spawn[1] * 16 - 48))
                except OSError:
                    return


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18300)
    parser.add_argument("--world", help="a small world that has been opened before")
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    folder = os.path.abspath(f"{options.work}/classes-{options.port}")
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    os.environ["CLASSES"] = folder

    def state(name):
        """What the server of the world in which this player is knows about them."""
        found = {}
        for path in sorted(glob.glob(folder + "/world-*.json"), key=os.path.getmtime):
            if time.time() - os.path.getmtime(path) < 2:
                with open(path) as file:
                    found.update({name: value for name, value in json.load(file).items()})
        return found.get(name, {"active": {}, "classes": [], "mana": 0, "minions": 0})

    def expect(requirement, what, condition, seconds=8):
        """`what` describes the mistake."""
        check(requirement, what, 0 if wait_for(condition, seconds) else 1, 0, "")

    def works(name, perk):
        return state(name)["active"].get(perk, 0)

    server = Server(options.work, options.world, options.port, MODS, {})
    try:
        mage, summoner = Hero(server.port, "Mia"), Hero(server.port, "Sam")
        with open(folder + "/owner.txt") as file:
            for line in file:
                requirement, what, value, limit, unit = line.rstrip("\n").split("|")
                check(requirement, what, float(value), float(limit), unit)
        with open(folder + "/owner.txt") as file:
            done = {line.split("|")[0] for line in file}
        for requirement in ("K1", "K2", "K3", "K4", "K5", "K6", "K7", "K9"):
            check(requirement, "was not checked on the player's own computer", int(requirement not in done), 0, "")
        with open(folder + "/perks.json") as file:
            perks = json.load(file)

        size = mage.choose([perks["Mage"]], [perks["Tough"]], [perks["Fury"]])
        check("K9", "size of the longest message", size, 32, "bytes")
        summoner.choose([perks["Summoner"]], [], [])
        expect("K8", "the server does not know the choices", lambda: works("Mia", "Mage") == 1 and works("Mia", "Tough") == 1 and works("Sam", "Summoner") == 1)
        expect("K8", "the other player did not hear the choices", lambda: any(kind == CHOICES and who == mage.id and bytes([perks["Mage"]]) in rest for kind, who, rest in summoner.heard))
        expect("K5", "the mage gets nothing from the summoner", lambda: works("Mia", "ManaFlow") == 1 and state("Mia")["mana"] == 120)
        check("K5", "a timed bond works before it was triggered", works("Sam", "Spark"), 0, "")
        mage.say(TRIGGER, bytes([perks["Spark"]]))
        expect("K5", "the summoner gets nothing from the mage", lambda: works("Sam", "Spark") == 1 and state("Sam")["minions"] == 3, 2)
        expect("K8", "the other player did not hear the trigger", lambda: any(kind == TRIGGER and who == mage.id for kind, who, _ in summoner.heard))
        expect("K5", "a timed bond does not end", lambda: not works("Sam", "Spark"), 6)

        # Two summoners give the same as one.
        third = Hero(server.port, "Tom")
        expect("K8", "somebody who joins later does not hear the choices", lambda: any(kind == CHOICES and who == mage.id and bytes([perks["Mage"]]) in rest for kind, who, rest in third.heard))
        third.choose([perks["Summoner"], perks["Tinkerer"]], [], [])
        expect("K5", "a class of another kind has no bond with a mage", lambda: works("Mia", "Workshop") == 0.5)
        expect("K1", "a kind of damage of its own does not work", lambda: abs(state("Tom").get("gadget", 0) - 1.1) < 0.001)
        check("K5", "the same bond counted twice, extra mana", abs(state("Mia")["mana"] - 120), 0, "")
        summoner.offset = third.offset = FAR
        expect("K5", "bonds work from far away", lambda: not works("Mia", "ManaFlow") and not works("Mia", "Workshop"))
        summoner.offset = third.offset = 0
        expect("K5", "bonds do not come back", lambda: works("Mia", "ManaFlow") == 1)

        mage.say(RELEASE, bytes([perks["Fury"], 120, 1]))
        expect("K8", "the server does not know the release", lambda: works("Mia", "Fury") == 1, 2)
        expect("K4", "the release does not end", lambda: not works("Mia", "Fury"), 5)
        expect("K8", "the other player did not hear the release", lambda: any(kind == RELEASE and who == mage.id for kind, who, _ in summoner.heard))

        # Too much, unknown and in the name of somebody else.
        third.choose([perks["Tinkerer"], perks["Summoner"], perks["Mage"], 99, perks["Tough"]], [perks["Tough"], perks["Quick"], perks["Tough"]], [])
        expect("K8", "the server accepts more than the rules allow", lambda: state("Tom")["classes"] == ["Tinkerer", "Summoner"] and works("Tom", "Tough") and not works("Tom", "Quick"))
        third.send(250, bytes([third.mods.index("ClassKit"), CHOICES, mage.id, 0, 0, 0]))
        expect("K8", "a message with a wrong sender is not taken for its real one", lambda: state("Tom")["classes"] == [])
        check("K8", "somebody could change the choices of another player", state("Mia")["classes"] != ["Mage"], 0, "")

        for hero in (mage, summoner, third):
            hero.heard.clear()
        time.sleep(5)
        check("K9", "messages while nothing changes, in 5 s", sum(len(hero.heard) for hero in (mage, summoner, third)), 0, "")

        # A real game sends its choices again when it arrives in another world.
        for hero, name in ((mage, "Mage"), (summoner, "Summoner")):
            hero.travel(0)
            wait_for(lambda: not hero.ready, 5)
        if not wait_for(lambda: mage.ready and summoner.ready, 40):
            raise SystemExit("the players did not arrive on the island")
        mage.heard.clear()
        mage.choose([perks["Mage"]], [], [perks["Fury"]])
        summoner.choose([perks["Summoner"]], [], [])
        expect("K8", "bonds do not work in another world", lambda: works("Mia", "ManaFlow") == 1, 15)
        expect("K8", "players in another world do not hear each other", lambda: any(who == summoner.id for _, who, _ in mage.heard))
        errors = sum(server.output().replace("Exception normal", "").count(word) for word in ("Exception", "Index was", "Object reference"))
    finally:
        server.stop()
    check("K9", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
