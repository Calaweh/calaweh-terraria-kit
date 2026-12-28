"""The flag that keeps the layout of a place, on a real server. This is the player: they dig, use the flag, and answer how much they still have.

usage: flag_test.py WORK_FOLDER [--world W.wld] [--port 18880]
"""
import argparse
import os
import shutil
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

USE_FLAG, TAKE_BACK, GIVE_BACK = 11, 12, 13  # The kinds of packets, see mods/PlaceKit/Packets.cs.
WOOD = 9


def packed(number):
    data = b""
    while number > 127:
        data, number = data + bytes([number & 127 | 128]), number >> 7
    return data + bytes([number])


def unpacked(data):
    numbers, number, shift = [], 0, 0
    for byte in data:
        number |= (byte & 127) << shift
        shift += 7
        if byte < 128:
            numbers.append(number)
            number = shift = 0
    return numbers


class Player(Bot):
    def __init__(self, port, name):
        self.asked = []
        super().__init__(port, name)

    def handle_mod_packet(self, body):
        if self.mods is None or self.mods[body[0]] != "PlaceKit":
            super().handle_mod_packet(body)
        elif body[1] == TAKE_BACK:
            place, count, *items = unpacked(body[2:])
            self.asked.append(dict(zip(items[::2], items[1::2])))
            one_less = {item: number - 1 for item, number in self.asked[-1].items()}
            answer = packed(place) + packed(len(one_less)) + b"".join(packed(item) + packed(number) for item, number in one_less.items())
            self.tell(GIVE_BACK, answer)
            self.tell(GIVE_BACK, answer)  # A second time must not count.

    def tell(self, kind, data):
        self.send(250, bytes([self.mods.index("PlaceKit"), kind]) + data)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18880)
    options = parser.parse_args()
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    path = os.path.abspath(f"{options.work}/flag-{options.port}.txt")
    for name in (path, path + ".dig", path + ".use"):
        if os.path.exists(name):
            os.remove(name)
    server = Server(options.work, options.world, options.port, ["PathKit", "ActionKit", "PlaceKit", "FlagProbe"], {}, variables={"FLAG_RESULT": path})
    lines, picked = [], 0
    try:
        bot = Player(options.port, "Owner")
        bot.interval = 20  # The probe moves them.
        if wait_for(lambda: os.path.exists(path + ".dig") or bot.gone, 30) and not bot.gone:
            wait_for(lambda: os.path.getsize(path + ".dig") > 0, 2)
            with open(path + ".dig") as file:
                x, y, other_x, other_y = map(int, file.read().split())
            for tile in ((x, y), (other_x, other_y)):
                bot.send(17, struct.pack("<BhhhB", 0, *tile, 0, 0))
        if wait_for(lambda: os.path.exists(path + ".use") or os.path.exists(path) or bot.gone, 30) and os.path.exists(path + ".use"):
            wait_for(lambda: os.path.getsize(path + ".use") > 0, 2)
            with open(path + ".use") as file:
                place, picked = map(int, file.read().split())
            bot.tell(USE_FLAG, packed(place))
        wait_for(lambda: os.path.exists(path) or bot.gone, 60)
        errors = server.output().count("Exception")
        asked = bot.asked
    finally:
        server.stop()
    if os.path.exists(path):
        with open(path) as file:
            lines = file.read().splitlines()
    check("D20", "the probe did not answer", int(not lines), 0, "")
    check("D20", f"the player is asked for something else: {asked}", int(asked != [{WOOD: picked}]), 0, "")
    for line in lines:
        if line.startswith("#"):
            print("      " + line[1:])
            continue
        requirement, what, value, limit, unit = line.split("|")
        check(requirement, what, float(value), float(limit), unit)
    check("D20", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
