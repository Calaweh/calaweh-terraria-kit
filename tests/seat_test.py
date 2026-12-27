"""Infuser on a real server: the chair, the injection, drugs, talents and parts, and what other players hear.

A probe (tests/probes/SeatProbe) plays the owner of a chair inside the server. Then two players who are only simulated sit and watch.
usage: seat_test.py WORK_FOLDER [--world W.wld] [--port 18320]
"""
import argparse
import json
import os
import shutil
import struct
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

MODS = ["ClassKit", "Infuser", "SeatProbe"]
STOPPED, SITTING = 255, 4


class Guest(Bot):
    def __init__(self, port, name):
        self.heard, self.seat = [], None  # (player, drug); where the feet are.
        super().__init__(port, name)

    def handle_mod_packet(self, body):
        if self.mods and self.mods[body[0]] == "Infuser":
            self.heard.append((body[1], body[2], len(body) + 3))
        else:
            super().handle_mod_packet(body)

    def say(self, drug, name=None):
        self.send(250, bytes([self.mods.index("Infuser"), self.id if name is None else name, drug]))

    def report_position(self):
        while not self.gone:
            time.sleep(self.interval)
            if self.ready:
                x, y, flags = (self.spawn[0] * 16, self.spawn[1] * 16 - 48, 0) if self.seat is None else (self.seat[0] - 10, self.seat[1] - 42, SITTING)
                looks_right = 64
                try:
                    self.send(13, bytes([self.id, looks_right, 0, flags, 0, 0]) + struct.pack("<ff", x, y))
                except OSError:
                    return


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18320)
    parser.add_argument("--world", help="a small world that has been opened before")
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    folder = os.path.abspath(f"{options.work}/seats-{options.port}")
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    os.environ["SEATS"] = folder

    def state(name):
        with open(folder + "/state.json") as file:
            return json.load(file).get(name, {"seated": False, "stage": "None", "drug": None})

    def expect(requirement, what, condition, seconds=5):
        """`what` describes the mistake."""
        check(requirement, what, 0 if wait_for(condition, seconds) else 1, 0, "")

    server = Server(options.work, options.world, options.port, MODS, {})
    try:
        with open(folder + "/owner.txt") as file:
            lines = [line.rstrip("\n").split("|") for line in file]
        for requirement, what, value, limit, unit in lines:
            check(requirement, what, float(value), float(limit), unit)
        for requirement in ("Q1", "Q2", "Q3", "Q4", "Q5", "Q6", "Q9"):
            check(requirement, "was not checked on the player's own computer", int(all(line[0] != requirement for line in lines)), 0, "")
        with open(folder + "/place.json") as file:
            place = json.load(file)

        ann, ben = Guest(server.port, "Ann"), Guest(server.port, "Ben")
        rage, adrenaline = place["drugs"]["Rage"], place["drugs"]["Adrenaline"]
        ann.seat = place["x"], place["y"]
        expect("Q7", "the server does not see who sits", lambda: state("Ann")["seated"])
        ann.say(rage)
        expect("Q7", "the others do not hear of an injection", lambda: (ann.id, rage) in [heard[:2] for heard in ben.heard])
        expect("Q7", "the server does not follow the injection", lambda: state("Ann")["stage"] == "Blast" and state("Ann")["drug"] == "Rage")
        expect("Q7", "the injection does not end", lambda: state("Ann")["stage"] == "None")
        ann.say(adrenaline)
        wait_for(lambda: state("Ann")["stage"] == "Reach", 3)
        ann.say(STOPPED)
        expect("Q7", "the others do not hear that it was broken off", lambda: (ann.id, STOPPED) in [heard[:2] for heard in ben.heard], 2)
        expect("Q7", "it goes on after it was broken off", lambda: state("Ann")["stage"] in ("Release", "None"), 1)
        check("Q7", "size of a message", max(heard[2] for heard in ben.heard), 8, "bytes")
        check("Q7", "messages come back to the sender", len(ann.heard), 0, "")

        time.sleep(1)
        ben.say(rage, name=ann.id)  # In the name of somebody else, and something unknown.
        ann.say(200)
        time.sleep(1)
        check("Q7", "somebody else can start an injection, or an unknown one", int(state("Ann")["stage"] != "None"), 0, "")
        ben.heard.clear()
        ann.heard.clear()
        time.sleep(4)
        check("Q9", "messages while nothing happens, in 4 s", len(ann.heard) + len(ben.heard), 0, "")
        ann.seat = None
        expect("Q7", "the server does not see that somebody stood up", lambda: not state("Ann")["seated"])
        errors = sum(server.output().replace("Exception normal", "").count(word) for word in ("Exception", "Index was", "Object reference"))
    finally:
        server.stop()
    check("Q9", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
