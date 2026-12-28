"""The gears and the elevator of the sunken temple on a real server, used by simulated players.

The players only say where they start and which keys they hold; the server moves them, so it shows whether the elevator carries them.
usage: machine_test.py WORK_FOLDER [--world W.wld] [--port 18900]
"""
import argparse
import os
import shutil
import struct
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import MAIN_WORLD, Bot, Server, wait_for
from perf_gate import check, results

MODS = ["PathKit", "PerfKit", "MonsterKit", "SubworldLibrary", "PlaceKit", "WorldKit", "WorldTravel", "MachineProbe"]
HEIGHT, JUMP = 42, 16
AXLES = ((10, 4), (7, 0), (3, 0))  # From the winch.


class Moment:
    def __init__(self, line):
        tick, count, top, powered, up, self.sizes, sent, late, *players = line.split()
        self.tick, self.count, self.sent = int(tick), int(count), int(sent)
        self.top, self.late, self.powered, self.up = float(top), float(late), powered == "1", up == "1"
        self.players = {name: tuple(map(float, rest)) for name, *rest in (p.split(":") for p in players)}  # x, feet, speed, life


class Machine:
    def __init__(self, log):
        self.log = log
        if not wait_for(lambda: os.path.exists(log + ".info") and os.path.exists(log), 30):
            raise SystemExit("no elevator on the island")
        time.sleep(0.5)
        with open(log + ".info") as file:
            self.left, self.low, self.high, self.x, self.y, self.axle, self.wall, self.npc = map(int, file.read().split()[:8])

    def moments(self, since=0):
        with open(self.log) as file:
            return [Moment(line) for line in file.read().split("\n")[:-1] if int(line.split()[0]) > since]

    def now(self):
        return self.moments()[-1]

    def put(self, bot, x, floor, keys=0, above=0):
        """`x` and `floor` in tiles."""
        bot.send(13, bytes([bot.id, keys, 0, 0, 0, 0]) + struct.pack("<ff", x * 16 - 10, floor * 16 - HEIGHT - above))

    def set_gear(self, bot, axle, size):
        """What the game sends after a right-click."""
        x, y = self.x + AXLES[axle][0] - 1, self.y + AXLES[axle][1] - 1
        body = struct.pack("<hhBBB", x, y, 3, 3, 0)
        for column in range(3):
            for row in range(3):
                body += bytes([0b101, 0, 0]) + struct.pack("<HhhH", self.axle, size * 54 + column * 18, row * 18, self.wall)
        bot.send(20, body)

    def wait(self, condition, seconds=20):
        return wait_for(lambda: condition(self.now()), seconds)


def visit(server, name):
    bot = Bot(server.port, name)
    bot.interval = 1e6  # From now on it moves only when the test says so.
    bot.travel(0)
    if not wait_for(lambda: bot.ready and bot.world and bot.world[1] == 1200 or bot.gone, 90) or bot.gone:
        raise SystemExit(name + " did not reach the island")
    time.sleep(1)
    return bot


def gaps(moments, name):
    """Largest distance between feet and surface."""
    return max((abs(m.players[name][1] - m.top) for m in moments), default=999)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18900)
    parser.add_argument("--world", help="a small world that has been opened before")
    options = parser.parse_args()
    folder = f"{options.work}/gate-{options.port}"
    shutil.rmtree(folder, ignore_errors=True)
    log = os.path.abspath(f"{options.work}/machine-{options.port}.txt")
    for old in (log, log + ".info"):
        if os.path.exists(old):
            os.remove(old)
    os.environ["MACHINE"] = log
    if options.world:
        server = Server(options.work, options.world, options.port, MODS, {})
    else:  # A new world gets its number, under which the island is stored, when it is opened for the second time.
        Server(options.work, None, options.port, MODS, {}).stop()
        server = Server(options.work, None, options.port, MODS, {})
    try:
        rider = visit(server, "Rider")
        m = Machine(log)
        lift, low, high = m.left + 2.5, m.low * 16, m.high * 16
        check("L3", "elevators that are missing or too many", abs(m.now().count - 1), 0, "")

        m.put(rider, lift, m.low, above=100)
        time.sleep(3)
        now = m.now()
        check("L4", "falls through the resting elevator", abs(now.players["Rider"][1] - low), 0.1, "px")
        check("L5", "moves without power", abs(now.top - low), 0, "px")

        start = m.now()
        for axle, size in enumerate((2, 3, 1)):
            m.set_gear(rider, axle, size)
        check("L5", "gears set by a player do not drive it", not m.wait(lambda n: n.powered, 5), 0, "")
        print(f"      gears {start.sizes} -> {m.now().sizes}")
        m.wait(lambda n: n.top == high)
        ride = [n for n in m.moments(start.tick) if n.powered]
        check("L4", "never arrives at the vault", abs(m.now().top - high), 0, "px")
        check("L4", "rider leaves the surface on the way up", gaps(ride, "Rider"), 0.1, "px")
        moving = [n for n in ride if low > n.top > high]
        print(f"      {(low - high) / 16:.0f} tiles in {len(moving) / 60:.1f} s")
        time.sleep(3)
        check("L4", "goes away again under someone who has just arrived", abs(m.now().top - high), 0, "px")

        m.put(rider, m.left - 3, m.high)
        time.sleep(1.5)
        check("L4", "leaves although a player is next to it", abs(m.now().top - high), 0, "px")
        start = m.now()
        m.put(rider, lift, m.high)
        m.wait(lambda n: high + 40 < n.top)
        m.put(rider, lift, m.now().top / 16, keys=JUMP)
        time.sleep(0.35)
        in_air = m.now()
        jumped = in_air.top - in_air.players["Rider"][1]
        x = m.moments()[-1].players["Rider"]
        m.wait(lambda n: n.top == low)
        time.sleep(0.5)
        check("L4", "jump during the ride too low", max(0, 16 - jumped), 0, "px")
        rider.send(13, bytes([rider.id, 0, 0, 0, 0, 0]) + struct.pack("<ff", x[0], low - HEIGHT - 60))
        time.sleep(1.2)
        check("L4", "does not land again after a jump", gaps([m.now()], "Rider"), 0.1, "px")

        m.put(rider, m.left - 6, m.high)
        check("L4", "does not come for a player in the vault", not m.wait(lambda n: n.top == high, 12), 0, "")
        start = m.now()
        m.put(rider, lift, m.high)
        m.wait(lambda n: n.top > high + 100)
        m.set_gear(rider, 2, 0)
        m.wait(lambda n: not n.powered, 3)
        check("L5", "without power it does not sink to the bottom", not m.wait(lambda n: n.top == low), 0, "")
        check("L4", "rider leaves the surface on the way down", gaps(m.moments(start.tick + 20), "Rider"), 0.1, "px")

        m.set_gear(rider, 2, 1)
        guest = visit(server, "Guest")
        m.put(rider, m.left + 8, m.low)
        m.put(guest, lift, m.low, above=300)  # Falls onto it with full speed.
        m.wait(lambda n: n.top == high)
        time.sleep(1)
        check("L4", "guest did not ride up", abs(m.now().players["Guest"][1] - high), 0.1, "px")
        check("L6", "guest never heard of the elevator", not any(struct.unpack_from("<h", b, 0)[0] >= 0 for b in guest.monsters.values()), 0, "")

        everything = m.moments()
        seconds = (everything[-1].tick - everything[0].tick) / 60
        check("L6", "another computer is behind or ahead, besides the delay", max(abs(n.late) for n in everything), 4, "px")  # One update.
        check("L6", "messages for each ride", everything[-1].sent / 7, 4, "")
        print(f"      {everything[-1].sent} messages in {seconds:.0f} s")
        check("L7", "players hurt by the elevator", sum(n.players[name][3] < 100 for n in everything[-1:] for name in n.players), 0, "")
        for bot in (rider, guest):
            bot.travel(MAIN_WORLD)
        time.sleep(3)
        errors = server.output().count("Exception")
        server.stop()

        os.remove(log + ".info")
        last = everything[-1].tick
        shutil.move(log, log + ".first")
        server = Server(options.work, options.world, options.port, MODS, {})
        rider = visit(server, "Rider")
        m = Machine(log)
        now = m.now()
        check("L8", "gears are not saved", now.sizes != "231", 0, "")
        check("L8", "elevators after a restart that are missing or too many", abs(now.count - 1), 0, "")
        m.put(rider, lift, m.low, above=10)
        check("L8", "does not work after a restart", not m.wait(lambda n: n.top == high), 0, "")
        check("L7", "errors in the server log", errors + server.output().count("Exception"), 0, "")
    finally:
        server.stop()
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
