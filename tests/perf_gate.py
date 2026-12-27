"""Fails (exit code 1) when a real server with MonsterKit misses a requirement from MonsterKit/REQUIREMENTS.md.

usage: perf_gate.py WORK_FOLDER [--world WORLD.wld] [--port PORT]
"""
import argparse
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server

PLAYERS = 8
MONSTERS = 150
# Captains bring 6 followers and pack hunters 5, so this adds up to 150. The goblins form teams by themselves.
GROUPS = {"Loner": 16, "Captain": 5, "Soldier": 25, "Swarmer": 20, "Hunter": 10, "PackHunter": 4, "GoblinMage": 6, "GoblinMarksman": 4, "GoblinGlider": 10}

results = []


def check(requirement, what, value, limit, unit):
    passed = value <= limit
    results.append(passed)
    print(f"{'PASS' if passed else 'FAIL'}  {requirement:3} {what:52} {value:8.2f} {unit:5} limit {limit}", flush=True)


def percentile(values, part):
    return sorted(values)[int((len(values) - 1) * part)]


def measure(server, bots, seconds):
    for bot in bots:
        bot.received = 0
        bot.updates.clear()
    open(server.probe + ".measure", "w").close()
    time.sleep(seconds)
    traffic = [bot.received / seconds / 1024 for bot in bots]
    os.remove(server.probe + ".measure")
    lines = server.ask(None, ".times").split("\n")
    return [[float(v) for v in line.split()] for line in lines], traffic


def server_orders(server):
    """slot -> (name, (logic, role, target, place))"""
    rows = [line.split() for line in server.ask(".dump", ".orders").split("\n") if line]
    return {int(row[0]): (row[1], tuple(int(v) for v in row[2:6])) for row in rows}


def differences(server, bots):
    """Monsters for which a player was last told something else than what the server has now."""
    orders = server_orders(server)
    # This is the end of the monster packet: logic, role, target, place.
    return sum(tuple(bot.monsters.get(slot, b"")[-4:]) != order for bot in bots for slot, (_, order) in orders.items())


def lasting_differences(server, bots, seconds=5):
    """0 as soon as everything agrees once. A new order takes up to a second to arrive, which is not an error."""
    fewest = differences(server, bots)
    end = time.time() + seconds
    while fewest and time.time() < end:
        time.sleep(0.1)
        fewest = min(fewest, differences(server, bots))
    return fewest


def print_sync_rates(server, bot, seconds):
    """Shows which kind of monster causes the traffic."""
    kinds = {}
    for slot, (name, _) in server_orders(server).items():
        kinds.setdefault(name, []).append(bot.updates.get(slot, 0) / seconds)
    print("      updates sent per monster per second: " + ", ".join(f"{name} {sum(r) / len(r):.2f}" for name, r in sorted(kinds.items())))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=17900)
    options = parser.parse_args()
    port = options.port
    server = Server(options.work, options.world, port, ["PathKit", "PerfKit", "BigWorld", "MonsterKit", "MonsterProbe"], {"MonsterKit_MonsterKitConfig": {"MaxMonsters": MONSTERS}})
    try:
        bots = [Bot(port, f"P{i}") for i in range(PLAYERS)]
        time.sleep(4)
        (_, coordination, _), _ = measure(server, bots, 5)
        check("N6", "coordination without monsters, average", sum(coordination) / len(coordination), 0.05, "ms")

        _, obeying, vanilla = (int(v) for v in server.ask(".foreign", ".foreign-result").split())
        check("F12", "monsters of another mod that ignore the director", 5 - obeying, 0, "")
        check("F7", "vanilla monster types touched by MonsterKit", vanilla, 0, "")

        for name, count in GROUPS.items():
            server.command(f"monsters {name.strip()} {count}")
            time.sleep(0.2)
        time.sleep(4)
        alive = len(server_orders(server))
        check("F9", "coordinated monsters", alive, MONSTERS, "")
        check("-", "monsters missing from the test", MONSTERS - alive, 5, "")

        (updates, coordination, monsters), traffic = measure(server, bots, 20)
        print(f"      all monster updates: median {percentile(monsters, 0.5):.2f} ms, p99 {percentile(monsters, 0.99):.2f} ms")
        print_sync_rates(server, bots[0], 20)
        check("N1", "coordination, p99", percentile(coordination, 0.99), 1, "ms")
        check("N4", "server update, p99", percentile(updates, 0.99), 12, "ms")
        check("N4", "server update, slowest", max(updates), 33, "ms")
        check("N5", "download per player, highest", max(traffic), 8, "KB/s")

        check("F8", "orders that players see differently", lasting_differences(server, bots), 0, "")
        late = [Bot(port, f"Late{i}") for i in range(4)]
        check("F8", "orders that 4 late players see differently", lasting_differences(server, late), 0, "")

        # The game does not send monsters to players who are far away. Orders change meanwhile, because the others walk around.
        away = bots[-1]
        away.x += 500
        for bot, speed in zip(bots, (30, -30)):
            bot.speed = speed
        time.sleep(3)
        for bot in bots:
            bot.speed = 0
        time.sleep(3)
        away.x -= 500
        check("F8", "orders seen differently after being far away", lasting_differences(server, [away]), 0, "")

        captains = {slot for slot, (name, _) in server_orders(server).items() if name == "Captain"}
        open(server.probe + ".kill", "w").close()
        time.sleep(1)
        orders = server_orders(server)
        recruits = [order for name, order in orders.values() if name == "Recruit"]
        lost = sum(role == 1 and orders.get(target, ("",))[0] != "Recruit" for _, role, target, _ in recruits)
        check("F2", f"recruits without a living leader ({len(captains)} captains killed)", lost, 0, "")
        check("F2", "squads that did not get exactly one new leader", abs(sum(role == 0 for _, role, _, _ in recruits) - len(captains)), 0, "")
        check("F8", "orders seen differently after that", lasting_differences(server, bots), 0, "")
        check("-", "players who lost the connection", sum(bot.gone for bot in bots), 0, "")
    finally:
        server.stop()
    check("-", "exceptions in the server output", server.output().lower().count("exception"), 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
