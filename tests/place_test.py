"""PlaceKit on a real server: places, their states, who may hurt whom, and what other players hear.

A probe (tests/probes/PlaceProbe) checks the rules with real weapons inside the server. Then simulated players join, attack and leave.
usage: place_test.py WORK_FOLDER [--world W.wld] [--port 18340]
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
from harness import Bot, Server, wait_for
from perf_gate import check, results

MODS = ["PathKit", "PlaceKit", "PlaceProbe"]
PLACE, REMOVED, STATE, DATA, DECLARE, APOLOGIZE, PAY = range(7)
NEAR = 14
CAMP = "PlaceProbe/Camp"


class Visitor(Bot):
    def __init__(self, port, name):
        self.heard = []  # (kind, id of the place, rest)
        super().__init__(port, name)

    def handle_mod_packet(self, body):
        if self.mods and self.mods[body[0]] == "PlaceKit":
            self.heard.append((body[1], body[2], body[3:]))
        else:
            super().handle_mod_packet(body)

    def say(self, kind, place, rest=b""):
        self.send(250, bytes([self.mods.index("PlaceKit"), kind, place]) + rest)

    def strike(self, slot, damage=50):
        self.send(28, struct.pack("<hBBBbfB", slot, damage, damage, 0, 1, 0, 0))


def explanations(work, port, since):
    """What PlaceKit has written about wrong calls of other mods on this server. Others may run at the same time."""
    for path in glob.glob(f"{work}/tml-run/tModLoader-Logs/server*.log"):
        if os.path.getmtime(path) >= since:
            with open(path, errors="replace") as file:
                text = file.read()
            if f"/gate-{port}/" in text:
                return [line for line in text.splitlines() if "[PlaceKit]: Mod.Call: " in line]
    return []


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18340)
    parser.add_argument("--world", help="a small world that has been opened before")
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    folder = os.path.abspath(f"{options.work}/places-{options.port}")
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    os.environ["PLACES"] = folder

    def state():
        with open(folder + "/state.json") as file:
            return json.load(file)

    def camp():
        return state()["places"][CAMP]

    def order(text):
        with open(folder + "/order.new", "w") as file:
            file.write(text)
        os.rename(folder + "/order.new", folder + "/order.txt")
        wait_for(lambda: not os.path.exists(folder + "/order.txt"), 5)

    def expect(requirement, what, condition, seconds=5):
        """`what` describes the mistake."""
        check(requirement, what, 0 if wait_for(condition, seconds) else 1, 0, "")

    since = time.time() - 1
    server = Server(options.work, options.world, options.port, MODS, {})
    try:
        ann, ben = Visitor(server.port, "Ann"), Visitor(server.port, "Ben")
        wait_for(lambda: os.path.exists(folder + "/state.json"), 60)  # Written after owner.txt.
        with open(folder + "/owner.txt") as file:
            lines = [line.rstrip("\n").split("|") for line in file]
        for requirement, what, value, limit, unit in lines:
            check(requirement, what, float(value), float(limit), unit)
        told = explanations(options.work, options.port, since)
        hints = ('no command "null"', 'no command "null"', 'no command "Nonsense"', 'no command "5"', "2 are needed", "must be a System.String", 'no place "nowhere"', 'no event "No/Event"', "could not be added")
        check("GA10", "wrong calls that the log does not explain", len(hints) - sum(hint in line and "Usage: " in line for hint, line in zip(hints, told)), 0, "")
        for requirement in ("R1", "R2", "R3", "R4", "R5", "R6", "R7", "R8", "R9", "R10", "R11", "V1", "V2", "V3", "V4", "V5", "V6", "V8", "V9", "V10", "V11", "V12", "J1", "J2", "J3", "J4", "J5", "J6", "J7", "J8", "J9", "J10", "GA1", "GA2", "GA3", "GA5", "GA7", "GA8", "GA10", "GA13", "J11", "O20", "O21", "O23", "O24", "O25", "O26"):
            check(requirement, "was not checked inside the server", int(all(line[0] != requirement for line in lines)), 0, "")

        number = camp()["Id"]
        expect("R4", "a player who joins does not hear of the places", lambda: all(any(kind == PLACE and CAMP.encode() in rest for kind, _, rest in bot.heard) for bot in (ann, ben)))
        expect("Y2", "a player near a place does not hear the rest", lambda: all(any(kind == NEAR and place == number for kind, place, _ in bot.heard) for bot in (ann, ben)))
        expect("R4", "the server does not know who is where", lambda: state()["here"] == {"Ann": CAMP, "Ben": CAMP})
        order("person")
        expect("R6", "nobody lives there", lambda: len(state()["people"]) == 1)
        slot, life = next((int(slot), life) for slot, life in state()["people"].items())

        def health():
            return state()["people"][str(slot)]

        for bot in (ann, ben):
            bot.heard.clear()
        time.sleep(4)
        check("R4", "messages while nothing happens, in 4 s", len(ann.heard) + len(ben.heard), 0, "")

        # A game that was changed to hit anybody.
        ann.strike(slot)
        time.sleep(1)
        check("R11", "damage to people from a player who did not declare war", life - health(), 0, "")
        for kind in (REMOVED, STATE):
            ben.say(kind, number, b"\1")
        ben.say(DECLARE, 99)
        time.sleep(0.5)
        check("R11", "a player can change a place", int(CAMP not in state()["places"] or camp()["state"] != "Calm"), 0, "")

        ann.say(DECLARE, number)
        expect("R7", "the server does not know of the war", lambda: camp()["enemies"] == ["player/Ann"])
        expect("R7", "the others do not hear of the war", lambda: any(kind == DATA and b"player/Ann" in rest for kind, _, rest in ben.heard))
        expect("R3", "the others do not hear that the state changed", lambda: any(kind == STATE for kind, _, _ in ben.heard))
        ann.strike(slot)
        expect("R9", "an enemy cannot hurt", lambda: health() < life, 3)
        now = health()
        ben.strike(slot)
        time.sleep(1)
        check("R11", "damage from a friend of the attacker", now - health(), 0, "")
        ben.say(APOLOGIZE, number)
        ann.say(APOLOGIZE, number)
        expect("R8", "an apology does not end the war", lambda: camp()["enemies"] == [] and camp()["angry"] == [])
        expect("R8", "the server does not ask for the money", lambda: any(kind == PAY for kind, _, _ in ann.heard))
        check("R8", "payments of somebody without a war, or twice", sum(kind == PAY for kind, _, _ in ben.heard) + sum(kind == PAY for kind, _, _ in ann.heard) - 1, 0, "")

        ben.say(DECLARE, number)
        expect("R7", "a second war cannot begin", lambda: camp()["enemies"] == ["player/Ben"])
        order("patience 10")
        ben.leave()
        expect("R8", "the war with a player who left does not end", lambda: camp()["enemies"] == [], 14)
        order("forbid")
        ann.say(DECLARE, number)
        time.sleep(1)
        check("R11", "war although the host forbids it", len(camp()["enemies"]), 0, "")

        ann.heard.clear()
        order("add")
        expect("R2", "a player does not hear of a new place", lambda: any(kind == PLACE and b"PlaceProbe/New" in rest for kind, _, rest in ann.heard))
        order("remove")
        expect("R2", "a player does not hear that a place is gone", lambda: any(kind == REMOVED for kind, _, _ in ann.heard))
        order("people")
        expect("V2", "new people do not appear", lambda: len(state()["residents"]) == 3)
        slots = [int(slot) for slot in state()["residents"]]
        expect("V2", "a player does not see them", lambda: all(slot in ann.monsters for slot in slots))
        time.sleep(2)
        ann.heard.clear()
        before = sum(ann.updates.get(slot, 0) for slot in slots)
        time.sleep(15)  # Sometimes somebody changes their mind several times in a row.
        check("V8", "messages about each of them per second", (sum(ann.updates.get(slot, 0) for slot in slots) - before) / 3 / 15, 0.7, "")
        check("V8", "messages about the list of people while nothing happens", sum(kind == DATA for kind, _, _ in ann.heard), 0, "")
        life = state()["residents"][str(slots[0])]
        ann.strike(slots[0], 120)
        time.sleep(1)
        check("V9", "damage to a resident in peace", life - state()["residents"][str(slots[0])], 0, "")

        order("raid")
        expect("J3", "an attack does not begin on the server", lambda: state()["happening"] == "Raid 1 1", 8)
        expect("J6", "a player does not hear of the attack", lambda: any(kind == DATA and b"PlaceProbe/Raid" in rest for kind, _, rest in ann.heard))
        late = Visitor(server.port, "Cid")
        expect("J6", "somebody who joins later does not hear of the attack", lambda: any(kind == NEAR and b"PlaceProbe/Raid" in rest for kind, _, rest in late.heard))
        late.heard.clear()
        time.sleep(5)
        check("J9", "messages about an attack per second", len(late.heard) / 5, 1.5, "")
        late.heard.clear()
        order("stop")
        expect("J6", "a player does not hear that the attack is over", lambda: any(kind == DATA for kind, _, _ in late.heard) and state()["happening"] == "")

        errors = sum(server.output().replace("Exception normal", "").count(word) for word in ("Exception", "Index was", "Object reference"))
    finally:
        server.stop()
    check("R4", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
