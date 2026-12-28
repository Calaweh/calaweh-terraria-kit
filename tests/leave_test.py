"""Players who keep moving while they travel on a slow network must not lose their connection.

usage: leave_test.py WORK_FOLDER [--world FILE] [--port 18400] [--round-trip 300] [--rounds 4]
"""
import argparse
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import MAIN_WORLD, Bot, Server, wait_for
from netsim import Network
from perf_gate import check, results

MODS = ["PathKit", "PerfKit", "BigWorld", "MonsterKit", "SubworldLibrary", "PlaceKit", "WorldKit", "WorldTravel"]


class Quitter(Bot):
    """Closes the game at the moment the server starts to move the player."""

    def handle_mod_packet(self, body):
        if self.mods is not None:
            self.leave()
            return
        super().handle_mod_packet(body)


def move(bots, world, home):
    """Everybody travels. Returns how many did not arrive."""
    for bot in bots:
        if not bot.gone:
            bot.travel(world)
    arrived = lambda bot: bot.ready and bot.world and (bot.world == home) == (world == MAIN_WORLD)
    wait_for(lambda: all(bot.gone or bot.kicked or arrived(bot) for bot in bots), 60)
    time.sleep(1.5)  # Late packets are still on their way.
    return sum(bot.gone or bot.kicked is not None or not arrived(bot) for bot in bots)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18400)
    parser.add_argument("--round-trip", type=float, default=300)
    parser.add_argument("--rounds", type=int, default=4)
    options = parser.parse_args()
    server = Server(options.work, options.world, options.port, MODS, {})
    try:
        network = Network(options.port, options.round_trip, 20, 0)
        bots = [Bot(network.port, f"Walker{i}") for i in range(4)]
        for bot in bots:
            bot.speed = 5
            bot.interval = 0.02
        home = bots[0].world
        for i in range(options.rounds):
            check("T2", f"round {i + 1}: players who did not arrive in the other world", move(bots, 0, home), 0, "")
            check("T2", f"round {i + 1}: players who did not arrive back home", move(bots, MAIN_WORLD, home), 0, "")
        for bot in bots:
            if bot.kicked:
                print(f"      {bot.name} was kicked: {bot.kicked}")
        # The next player gets the place of the one who left.
        quitter = Quitter(network.port, "Quitter")
        quitter.travel(0)
        wait_for(lambda: quitter.gone, 10)
        time.sleep(2)
        successor = Bot(network.port, "Successor")
        check("-", "the successor has another place", successor.id != quitter.id, 0, "")
        check("T3", "successor of a player who quit while travelling: cannot travel", move([successor], 0, home), 0, "")

        # The other world closes when the last player leaves it. Somebody else may be on the way there at that very moment.
        first, second = successor, bots[0]
        move(bots, MAIN_WORLD, home)
        failed = {"sent back": 0, "waits forever": 0}
        for i in range(6):
            late = i * 0.12
            first.travel(MAIN_WORLD)
            time.sleep(late)
            second.travel(0)
            if not wait_for(lambda: second.ready and second.world not in (None, home), 12):
                failed["waits forever" if second.world is None else "sent back"] += 1
                print(f"      {late:.2f} s after the last one left: {second.name} is in {second.world}")
                if second.world is None:
                    break
                move([second], 0, home)
            wait_for(lambda: first.ready and first.world == home, 10)
            first, second = second, first
        for result, count in failed.items():
            check("T5", f"travels while the last one leaves the other world: {result}", count, 0, "")

        # An empty world must still close, because its server needs much memory. The next journey then starts a new server.
        started = server.output().count("Finding Mods")
        move(bots + [successor], MAIN_WORLD, home)
        time.sleep(13)
        check("T5", "cannot travel to a world that has closed", move([first], 0, home), 0, "")
        wait_for(lambda: server.output().count("Finding Mods") > started, 30)  # A slow computer needs long to start a server.
        check("T5", "empty worlds that did not close after 10 s", started + 1 - server.output().count("Finding Mods"), 0, "")
    finally:
        server.stop()
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
