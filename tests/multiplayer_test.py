"""16 simulated players on a bad network walk, travel, lose their connection, quit and come back in random order.
Afterwards everybody must see the same world. Exit code 1 when something is wrong.

The same --seed gives every player the same list of actions, so a failure can be repeated.

usage: multiplayer_test.py WORK_FOLDER [--seed N] [--players 16] [--round-trip 100] [--jitter 20] [--loss 0.01] [--seconds 40]
"""
import argparse
import collections
import os
import random
import sys
import threading
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import MAIN_WORLD, Bot, Server, wait_for
from netsim import Network
from perf_gate import check, lasting_differences, measure, percentile, results, server_orders

MODS = ["PathKit", "PerfKit", "BigWorld", "MonsterKit", "MonsterProbe", "SubworldLibrary", "PlaceKit", "WorldKit", "WorldTravel"]
MONSTERS = {"Loner": 16, "Captain": 5, "Soldier": 25, "Swarmer": 40, "Hunter": 10, "PackHunter": 4}  # 150 with their followers.
ACTIONS = {"walk": 4, "far away": 2, "travel": 3, "lose connection": 2, "quit and rejoin": 1}
TRIP_TIMEOUT = 30


class Player:
    def __init__(self, network, name, seed):
        self.network, self.name = network, name
        self.random = random.Random(f"{seed} {name}")
        self.home = None
        self.trips = []  # seconds
        self.journeys = []  # start, end, direction
        self.done = collections.Counter()
        self.problems = []
        self.join()

    def join(self):
        for attempt in range(3):
            try:
                self.bot = Bot(self.network.port, self.name)
                break
            except SystemExit:  # Who quits without a connection is still on the server for a few seconds. The game refuses a second one with this name.
                if attempt == 2:
                    raise
                time.sleep(2)
        # A player who quit in the other world comes back in the main world.
        self.home = self.home or self.bot.world

    @property
    def is_home(self):
        return self.bot.world == self.home

    def travel(self):
        start = time.time()
        old = self.bot.world
        cut = self.network.is_cut(self.bot.socket)
        target = "home" if not self.is_home else "to the other world"
        self.bot.travel(0 if self.is_home else MAIN_WORLD)
        if wait_for(lambda: self.bot.gone or (self.bot.ready and self.bot.world not in (None, old)), TRIP_TIMEOUT) and not self.bot.gone:
            if not cut:  # Otherwise this would measure how long the connection was gone.
                self.trips.append(time.time() - start)
                self.journeys.append((start, time.time(), target))
        else:
            self.problems.append(f"{self.name} did not arrive after {'losing the connection' if self.bot.gone else f'{TRIP_TIMEOUT} s'}, "
                                 f"from {old}, now {self.bot.world}, kicked: {self.bot.kicked}")

    def act(self, action):
        bot = self.bot
        if action == "walk":
            bot.speed = self.random.choice((-30, -15, 15, 30))
        elif action == "far away":
            bot.x = self.random.uniform(200, bot.world[1] - 200)
        elif action == "travel":
            self.travel()
        elif action == "lose connection":
            self.network.cut(bot.socket, self.random.uniform(0.5, 3))
        else:
            bot.leave()
            time.sleep(2)
            self.join()

    def play(self, end):
        try:
            while time.time() < end and not self.problems:
                action = self.random.choices(list(ACTIONS), ACTIONS.values())[0]
                self.act(action)
                self.done[action] += 1
                time.sleep(self.random.uniform(0.5, 2.5))
                self.bot.speed = 0
                if self.bot.gone:
                    self.problems.append(f"{self.name} lost the connection after: {action}, kicked: {self.bot.kicked}")
                self.bot.x = min(max(self.bot.x, 100), self.bot.world[1] - 100)  # Stay inside the world.
        except (Exception, SystemExit) as error:
            self.problems.append(f"{self.name}: {error!r}")


def wrong_views(players):
    """Players who see somebody that is not in their world, or miss somebody who is."""
    ids = {world: {p.bot.id for p in players if p.is_home == world} for world in (True, False)}
    return [p.name for p in players if p.bot.players != ids[p.is_home] - {p.bot.id}]


def spawn(server, monsters):
    for name, count in monsters.items():
        server.command(f"monsters {name} {count}")
        time.sleep(0.2)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18200)
    parser.add_argument("--seed", type=int, default=1)
    parser.add_argument("--players", type=int, default=16)
    parser.add_argument("--round-trip", type=float, default=100)
    parser.add_argument("--jitter", type=float, default=20)
    parser.add_argument("--loss", type=float, default=0.01)
    parser.add_argument("--seconds", type=float, default=40)
    options = parser.parse_args()
    print(f"      {options.players} players, {options.round_trip:.0f} ms round trip, {options.jitter:.0f} ms jitter, {options.loss:.1%} loss, seed {options.seed}")

    server = Server(options.work, options.world, options.port, MODS, {"MonsterKit_MonsterKitConfig": {"MaxMonsters": 150}})
    try:
        network = Network(options.port, options.round_trip, options.jitter, options.loss, options.seed)
        players = [Player(network, f"P{i}", options.seed) for i in range(options.players)]
        time.sleep(3)

        spawn(server, MONSTERS)
        time.sleep(3)
        check("-", "monsters missing from the test", 150 - len(server_orders(server)), 5, "")
        (updates, _, _), traffic = measure(server, [p.bot for p in players], 12)
        print(f"      server update while standing: median {percentile(updates, 0.5):.1f} ms")
        check("P2", "standing among 150 monsters: server update, p99", percentile(updates, 0.99), 12, "ms")
        check("P4", "standing among 150 monsters: slowest", max(updates), 33, "ms")
        check("N3", "standing among 150 monsters: download per player", max(traffic), 8, "KB/s")

        end = time.time() + options.seconds
        threads = [threading.Thread(target=p.play, args=(end,), daemon=True) for p in players]
        for thread in threads:
            thread.start()
        (updates, _, _), _ = measure(server, [], options.seconds)
        for thread in threads:
            thread.join(TRIP_TIMEOUT + 25)
        problems = [problem for p in players for problem in p.problems]
        print("      actions: " + ", ".join(f"{name} {count}" for name, count in sorted(sum((p.done for p in players), collections.Counter()).items())))
        print("\n".join("      " + problem for problem in problems) or "      no problems on the way")
        check("-", "players who got stuck or lost the connection", len(problems), 0, "")
        print(f"      server update while they do this: median {percentile(updates, 0.5):.1f} ms")
        check("P3", "random actions: server update, p99", percentile(updates, 0.99), 12, "ms")
        check("P4", "random actions: slowest", max(updates), 33, "ms")
        trips = [trip for p in players for trip in p.trips] or [TRIP_TIMEOUT]
        for start, arrival, target in sorted(j for p in players for j in p.journeys):
            if arrival - start > 1.5:
                print(f"      slow: {arrival - start:.1f} s {target}, {start - end + options.seconds:.1f} s after the beginning")
        check("T4", f"{len(trips)} trips, median", percentile(trips, 0.5), 2, "s")
        check("T4", f"{len(trips)} trips, slowest", max(trips), 2, "s")

        players = [p for p in players if not p.bot.gone]
        wait_for(lambda: not wrong_views(players), 5)
        check("-", f"players who see the wrong people ({sum(not p.is_home for p in players)} in the other world)", len(wrong_views(players)), 0, "")

        # Those at home meet new monsters first. The others arrive later and must still get every order.
        travellers = [p for p in players if not p.is_home]
        for p in players:
            if p.is_home:
                p.bot.x = p.bot.spawn[0]
        spawn(server, {"PackHunter": 2, "Captain": 2, "Soldier": 10})
        time.sleep(3)
        for p in travellers:
            p.travel()
        check("-", "players who could not come home", sum(not p.is_home for p in players), 0, "")
        wait_for(lambda: not wrong_views(players), 5)
        check("-", "players who see the wrong people, all at home", len(wrong_views(players)), 0, "")
        check("-", "monsters missing from the comparison", max(0, 20 - len(server_orders(server))), 0, "")
        check("F8", "orders that players see differently", lasting_differences(server, [p.bot for p in players]), 0, "")
        check("-", "players who lost the connection", sum(p.bot.gone for p in players), 0, "")
    finally:
        server.stop()
    check("-", "exceptions in the server output", server.output().lower().count("exception"), 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
