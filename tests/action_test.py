"""ActionKit on a real server: a boss with stages and parts, monsters that break blocks, and moves of players that others see.

usage: action_test.py WORK_FOLDER [--world W.wld] [--port 18860]
"""
import argparse
import os
import shutil
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

REQUIREMENTS = ("Z4", "Z7", "Z8", "Z9", "Z10", "Z11", "Z12", "Z13", "Z14", "Z15", "Z16", "Z17", "Z18", "GA12")
MOVE = 0  # The kind of packet.


class Player(Bot):
    """Remembers what ActionKit tells about the other players."""

    def __init__(self, port, name):
        self.moves = []
        super().__init__(port, name)

    def handle_mod_packet(self, body):
        if self.mods is not None and self.mods[body[0]] == "ActionKit":
            self.moves.append(body[1:])
        else:
            super().handle_mod_packet(body)

    def move(self, player, number, kind, aim, seed):
        self.send(250, bytes([self.mods.index("ActionKit"), MOVE, player, number, kind + 1]) + struct.pack("<ffi", *aim, seed))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18860)
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    path = os.path.abspath(f"{options.work}/action-{options.port}.txt")
    for name in (path, path + ".go", path + ".count"):
        if os.path.exists(name):
            os.remove(name)
    server = Server(options.work, options.world, options.port, ["PathKit", "ActionKit", "ActionProbe"], {}, variables={"ACTION_RESULT": path})
    try:
        watcher, mover = Player(options.port, "Watcher"), Player(options.port, "Mover")
        watcher.interval = mover.interval = 20  # The probe moves them.
        bots = (watcher, mover)
        if wait_for(lambda: os.path.exists(path + ".go") or any(bot.gone for bot in bots), 60) and not mover.gone:
            with open(path + ".go") as file:
                dodge = int(file.read().split("\n")[0])
            mover.move(watcher.id, 5, dodge, (123, 456), 77)  # It says that somebody else moves. The server knows better.
            mover.move(mover.id, 6, 100, (0, 0), 1)  # A move that does not exist.
            wait_for(lambda: watcher.moves, 5)
            check("Z12", "messages to the others", abs(len(watcher.moves) - 1), 0, "")
            told = watcher.moves[0] if watcher.moves else b"\0" * 15
            check("Z12", "the others hear something else", int(told != bytes([MOVE, mover.id, 5, dodge + 1]) + struct.pack("<ffi", 123, 456, 77)), 0, "")
            check("Z12", "messages back to the sender", len(mover.moves), 0, "")
        wait_for(lambda: os.path.exists(path + ".count") or watcher.gone, 30)
        before = watcher.received
        done = wait_for(lambda: os.path.exists(path) or any(bot.gone for bot in bots), 40) and not any(bot.gone for bot in bots)
        traffic = (watcher.received - before) / 8 / 1000
        errors = server.output().count("Exception")
    finally:
        server.stop()
    lines = []
    if done:
        with open(path) as file:
            lines = file.read().splitlines()
    for line in lines:
        if line.startswith("#"):
            print("      " + line[1:])
            continue
        requirement, what, value, limit, unit = line.split("|")
        check(requirement, what, float(value), float(limit), unit)
    for requirement in REQUIREMENTS:
        check(requirement, "was not checked", int(not any(line.startswith(requirement + "|") for line in lines)), 0, "")
    print(f"      100 bosses that fight all the time: {traffic:.1f} KB/s for one player")
    check("Z13", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
