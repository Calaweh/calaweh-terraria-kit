"""Players quit in the other world, or on the way there, while others join at once and get their places.

usage: rejoin_test.py WORK_FOLDER [--world FILE] [--port 18420] [--seconds 45]
Seven players do nothing else, about 300 times in 45 seconds. Without the corrections in SafeLeaving.cs about one of 20 got stuck,
and half of all were refused because the server was full of players who had quit long ago. The few that are left come from threads of the game and
of SubworldLibrary that use the same place at the same moment.
"""
import argparse
import collections
import os
import random
import sys
import threading
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

MODS = ["PathKit", "PerfKit", "BigWorld", "MonsterKit", "SubworldLibrary", "PlaceKit", "WorldKit", "WorldTravel"]


class Guest(Bot):
    """Remembers when something arrives that it cannot read."""
    confused = 0

    def handle_mod_packet(self, body):
        try:
            super().handle_mod_packet(body)
        except (IndexError, UnicodeDecodeError):
            Guest.confused += 1  # It gets no further, so it is also counted as one without an answer.
            self.leave()


reasons = collections.Counter()


def play(port, name, end, count):
    pick, number = random.Random(name), 0
    while time.time() < end:
        number += 1
        try:
            guest = Guest(port, f"{name}n{number}")
        except SystemExit as error:
            count["refused"] += 1
            reasons[str(error).split(": ", 1)[-1]] += 1
            continue
        count["joined"] += 1
        old = guest.world
        guest.travel(0)
        if pick.random() < 0.4:
            time.sleep(pick.uniform(0, 0.1))  # Quits on the way.
        elif not wait_for(lambda: guest.gone or (guest.ready and guest.world not in (None, old)), 12) or guest.gone:
            count["not arrived"] += 1
            print(f"      {guest.name} did not arrive: place {guest.id}, gone {guest.gone}, kicked {guest.kicked}, ready {guest.ready}, world {guest.world}")
        else:
            time.sleep(pick.uniform(0, 0.4))
        guest.leave()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18420)
    parser.add_argument("--seconds", type=float, default=45)
    options = parser.parse_args()
    server = Server(options.work, options.world, options.port, MODS, {})
    try:
        host = Bot(options.port, "Host")  # Keeps the other world open.
        home = host.world
        host.travel(0)
        check("T6", "the other world does not open", not wait_for(lambda: host.ready and host.world not in (None, home), 60), 0, "")
        end, count = time.time() + options.seconds, collections.Counter()
        threads = [threading.Thread(target=play, args=(options.port, f"G{i}", end, count)) for i in range(7)]
        for thread in threads:
            thread.start()
        for thread in threads:
            thread.join()
        print("      " + ", ".join(f"{what} {number}" for what, number in count.items()))
        print(f"      refused: {dict(reasons)}")
        check("T6", "less than 100 players joined", count["joined"] < 100, 0, "")
        tried = count["joined"] + count["refused"]
        stuck = count["not arrived"] + sum(number for reason, number in reasons.items() if "no answer" in reason)
        print(f"      {Guest.confused} got what was meant for the one before them")
        check("T6", "new players who got stuck, of 100", (stuck + Guest.confused) / tried * 100, 1, "")
        # The game itself refuses about one of 200 who take a place in the very moment in which it is given up. They can join again at once.
        check("T6", "new players who were refused, of 100", count["refused"] / tried * 100, 3, "")
        check("T6", "the one who stayed lost the connection", host.gone, 0, "")
    finally:
        server.stop()
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
