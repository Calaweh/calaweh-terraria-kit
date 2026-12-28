"""Two real tModLoader clients play by themselves on a slow network, and the monsters on their screens are compared.

Runs from WSL. The server runs here, the clients run on Windows with your own Steam copy of the game, so Steam must be running.
Two small game windows appear for about a minute. They use their own temporary folder: your players, worlds and settings are not touched.

usage: client_test.py WORK_FOLDER --game "/mnt/d/.../steamapps/common/tModLoader" [--clients 2] [--round-trip 100]
       --smooth 144: are the extra frames really smoother?  --teleports: do teleports and world travel work?  --extra-mod FILE.tmod: with this client mod
"""
import argparse
import bisect
import collections
import json
import os
import re
import shutil
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from boat_world_test import new_log_lines
from harness import Server, wait_for
from netsim import Network
from perf_gate import check, percentile, results

MODS = ["PathKit", "PerfKit", "BigWorld", "MonsterKit", "MonsterProbe"]
MONSTERS = {"Loner": 10, "Captain": 3, "Soldier": 15, "Swarmer": 30, "Hunter": 10, "PackHunter": 2}  # 98 with their followers.
VISIBLE = 48  # Pixels. A bigger jump in one update is what a player calls teleporting (3 blocks).
SETTINGS = {
    "Fullscreen": False, "WindowMaximized": False, "DisplayWidth": 800, "DisplayHeight": 600, "VolumeSound": 0.0, "VolumeMusic": 0.0, "VolumeAmbient": 0.0,
    "ThrottleWhenInactive": False,  # Otherwise the game slows down when its window is not in front.
    # Without these the game first asks questions.
    "Language": "en-US", "QuickLaunch": True, "LastLaunchedVersion": 279, "LastLaunchedTModLoaderVersion": "2026.10.3.1", "BetaUpgradeWelcomed144": True, "SeenFirstLaunchModderWelcomeMessage": True,
}
POWERSHELL = "/mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe"


def windows_path(path):
    return subprocess.check_output(["wslpath", "-w", path], text=True).strip()


def windows_temp():
    path = subprocess.check_output(["/mnt/c/Windows/System32/cmd.exe", "/c", "echo %TEMP%"], text=True, cwd="/mnt/c", stderr=subprocess.DEVNULL).strip()
    return subprocess.check_output(["wslpath", "-u", path], text=True).strip()


class Client:
    def __init__(self, options, port, number):
        self.name = f"Robot{number}"
        self.folder = f"{windows_temp()}/monsterkit-test-{number}"
        shutil.rmtree(self.folder, ignore_errors=True)
        os.makedirs(self.folder + "/Mods")
        os.makedirs(self.folder + "/workshop/content/1281930")  # Empty, so problems with your subscribed mods do not stop the test.
        mods = options.mods + [os.path.basename(path)[:-5] for path in options.extra_mod]
        for path in [f"{options.work}/save2/Mods/{mod}.tmod" for mod in options.mods] + options.extra_mod:
            shutil.copyfile(path, f"{self.folder}/Mods/{os.path.basename(path)}")
        with open(self.folder + "/Mods/enabled.json", "w") as file:
            json.dump(mods, file)
        with open(self.folder + "/config.json", "w") as file:
            json.dump({**SETTINGS, "Language": options.language, **({"DisplayWidth": 1920, "DisplayHeight": 991} if options.uncapped else {})}, file)
        self.result = self.folder + "/result.txt"
        self.output = f"{options.work}/client-{number}.txt"
        folder = windows_path(self.folder)
        self.process = subprocess.Popen(
            [options.game + "/dotnet/dotnet.exe", "tModLoader.dll", "-tmlsavedirectory", folder, "-steamworkshopfolder", folder + "\\workshop", "-join", "127.0.0.1", "-port", str(port),
             "-player", self.name, "-probe", folder + "\\result.txt", "-probeseconds", str(options.seconds), *(["-probeuncapped"] if options.uncapped else []),
             *(["-probesmooth", str(options.smooth)] if options.smooth else []), *(["-probeteleport"] if options.teleports else []), *(["-probeboat", options.pier] if options.boat else [])],
            cwd=options.game, stdin=subprocess.DEVNULL, stdout=open(self.output, "wb"), stderr=subprocess.STDOUT)

    def error(self):
        with open(self.output, errors="replace") as file:
            return next((line.strip() for line in file if "error occurred while loading" in line or "/FATAL]" in line), None)

    def close(self):
        """Ends only the game that was started with this client's folder."""
        name = os.path.basename(self.folder)
        subprocess.run([POWERSHELL, "-NoProfile", "-Command", "Get-CimInstance Win32_Process -Filter \"Name='dotnet.exe'\" | "
                        f"Where-Object {{ $_.CommandLine -like '*\\{name} *' }} | ForEach-Object {{ Stop-Process -Id $_.ProcessId -Force }}"], timeout=30)

    def read(self):
        """what -> rows of (time, slot, name, values...)"""
        rows = collections.defaultdict(list)
        with open(self.result) as file:
            for line in file:
                what, moment, *rest = line.split()
                rows[what].append((int(moment), *rest))
        return rows


def differences_between_screens(first, second):
    """Distance between the same monster on two screens at the same moment."""
    tracks = collections.defaultdict(list)
    for moment, slot, name, x, y in second["position"]:
        tracks[slot, name].append((moment, float(x), float(y)))
    distances = []
    for moment, slot, name, x, y in first["position"]:
        track = tracks[slot, name]
        i = bisect.bisect_left(track, (moment,))
        if 0 < i < len(track) and track[i][0] - track[i - 1][0] < 250:
            (t0, x0, y0), (t1, x1, y1) = track[i - 1], track[i]
            part = (moment - t0) / (t1 - t0)
            distances.append(((x0 + (x1 - x0) * part - float(x)) ** 2 + (y0 + (y1 - y0) * part - float(y)) ** 2) ** 0.5)
    return distances


def by_kind(rows, summarize):
    kinds = collections.defaultdict(list)
    for row in rows:
        kinds[row[2]].append(float(row[3]))
    return ", ".join(f"{kind} {summarize(values)}" for kind, values in sorted(kinds.items()))


def report_smooth(view):
    """Of the frames between two updates: how many show something new."""
    total = [sum(float(row[i]) for row in view["smooth"]) for i in range(1, 11)]
    share = lambda part, whole: part / whole * 100 if whole else 0
    for name, (frames, moved, steps, shake) in (("normal monsters", total[0:4]), ("monsters being corrected", total[4:8])):
        print(f"      {name}: {share(frames, total[0] + total[4]):.0f}% of the time, moved in {share(moved, frames):.0f}% of the extra frames, uneven by {shake / max(1, steps):.2f} pixels per frame")
    print(f"      camera while walking: moved in {share(total[9], total[8]):.0f}% of the extra frames")


def check_teleports(clients, views):
    for client, view in zip(clients, views):
        other = next((v for v in views if v is not view), None)
        not_compared = 0
        for moment, kind, distance in view["teleport"]:
            text = f"{client.name} {kind}: moved {distance} pixels"
            if other:
                own = max((r for r in view["player"] if r[1] == client.name and r[0] < moment), key=lambda r: r[0])  # Just before the next teleport.
                shown = min((r for r in other["player"] if r[1] == client.name and abs(r[0] - own[0]) < 700), key=lambda r: abs(r[0] - own[0]), default=None)
                if shown:
                    apart = ((float(own[3]) - float(shown[3])) ** 2 + (float(own[4]) - float(shown[4])) ** 2) ** 0.5
                    check("T1", text + ", other screen differs by", apart, 250, "px")
                else:
                    not_compared += 1
            check("T1", f"{client.name} {kind}: did not teleport", float(distance) < 200 and kind != "recall", 0, "")
        for moment, kind, arrived, size, distance in view["trip"]:
            check("T2", f"{client.name} {kind}: did not arrive ({size}, {distance} pixels from spawn)", arrived != "1", 0, "")
        # One player is a few seconds ahead, so the other may not be in the same world for the first or last teleports.
        if other:
            check("-", f"{client.name}: compared teleports missing ({not_compared} not compared)", max(0, 5 - len(view["teleport"]) + not_compared), 0, "")
        check("-", f"{client.name}: teleports and trips missing", 12 - len(view["teleport"]) - len(view["trip"]), 0, "")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--game", required=True)
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18300)
    parser.add_argument("--clients", type=int, default=2)
    parser.add_argument("--round-trip", type=float, default=100)
    parser.add_argument("--jitter", type=float, default=20)
    parser.add_argument("--loss", type=float, default=0.01)
    parser.add_argument("--seconds", type=int, default=40)
    parser.add_argument("--uncapped", action="store_true", help="only measure how many frames per second this computer can draw, at 1920x991")
    parser.add_argument("--smooth", type=int, default=0, metavar="FPS", help="draw this many frames per second and measure how smooth they are, at 1920x991")
    parser.add_argument("--teleports", action="store_true")
    parser.add_argument("--boat", action="store_true", help="sail to the island and back; creates a new world, because it needs a pier")
    parser.add_argument("--language", default="en-US")
    parser.add_argument("--extra-mod", action="append", default=[], metavar="FILE", help="also load this mod, only in the clients")
    parser.add_argument("--keep", action="store_true", help="keep the folders with screenshots and measurements")
    options = parser.parse_args()
    options.uncapped = options.uncapped or options.smooth > 0
    options.mods = MODS + (["SubworldLibrary", "PlaceKit", "WorldKit", "WorldTravel"] if options.teleports or options.boat else [])
    print(f"      {options.clients} real clients, {options.round_trip:.0f} ms round trip, {options.jitter:.0f} ms jitter, {options.loss:.1%} loss")

    clients = []
    started = time.time()
    server = Server(options.work, options.world, options.port, options.mods, {"MonsterKit_MonsterKitConfig": {"MaxMonsters": 150}})
    try:
        if options.boat:
            options.pier = next("{},{}".format(*re.search(r"left side: built at \{X:(\d+) Y:(\d+)", line).groups()) for line in new_log_lines(options.work, started) if "left side: built" in line)
        network = Network(options.port, options.round_trip, options.jitter, options.loss)
        for i in range(options.clients):
            clients.append(Client(options, network.port, i + 1))
            time.sleep(4)  # Two games that start at the same moment want the same log file.
        joined = wait_for(lambda: server.output().count(" has joined") >= options.clients or any(c.error() for c in clients), 80)
        for client in clients:
            if client.error():
                print(f"      {client.name}: {client.error()}, see {client.output}")
        check("-", "clients that did not join", options.clients - server.output().count(" has joined"), 0, "")
        if not joined:
            return 1
        for name, count in MONSTERS.items():
            server.command(f"monsters {name} {count}")
            time.sleep(0.1)
        wait_for(lambda: all(os.path.exists(c.result) for c in clients), 150 if options.teleports or options.boat else options.seconds + 40)
        check("-", "clients without a result", sum(not os.path.exists(c.result) for c in clients), 0, "")
        clients_with_result = [c for c in clients if os.path.exists(c.result)]
        views = [c.read() for c in clients_with_result]
    finally:
        server.stop()
        for client in clients:
            try:
                client.process.wait(20)
            except subprocess.TimeoutExpired:
                client.close()
        if not options.keep:
            time.sleep(3)  # A closing game still writes its settings.
            for client in clients:
                shutil.rmtree(client.folder, ignore_errors=True)

    if options.boat:
        for client, view in zip(clients_with_result, views):
            answers = {row[1]: row[2:] for row in view["boat"]}
            print(f"      {client.name}: {answers}")
            check("B3", f"{client.name}: menus that did not open", 2 - sum(answers.get(menu) == ("1",) for menu in ("menu", "menu2")), 0, "")
            check("B3", f"{client.name}: distance from the island's pier", float(answers.get("island", (99999,))[0]), 200, "px")
            check("B4", f"{client.name}: distance from the boat they left from", float(answers.get("home", (99999,))[0]), 200, "px")
        print(f"{sum(results)} of {len(results)} passed")
        return 0 if all(results) else 1

    if options.teleports:
        check_teleports(clients_with_result, views)
        print(f"{sum(results)} of {len(results)} passed")
        return 0 if all(results) else 1

    if options.uncapped:
        frames = [float(row[2]) for row in views[0]["fps"]]
        print(f"      frames per second: median {percentile(frames, 0.5):.0f}, slowest second {min(frames):.0f}, fastest {max(frames):.0f}")
        print(f"      time to prepare one frame: median {percentile([float(row[3]) for row in views[0]['fps']], 0.5):.1f} ms")
        if options.smooth:
            report_smooth(views[0])
        if options.clients == 1:
            return 0

    for client, view in zip(clients_with_result, views):
        corrections = [float(row[3]) for row in view["correction"]]
        jumps = [float(row[3]) for row in view["jump"]]
        frames = [int(row[1]) for row in view["fps"]]
        print(f"      {client.name}: {len(corrections)} corrections, 95% per kind: " + by_kind(view["correction"], lambda v: f"{percentile(v, 0.95):.0f}"))
        print(f"      {client.name}: jumps over {VISIBLE} pixels per kind: " + (by_kind([r for r in view["jump"] if float(r[3]) > VISIBLE], len) or "none"))
        check("-", "corrections missing from the test", max(0, 500 - len(corrections)), 0, "")
        if not corrections:
            continue
        check("N7", f"{client.name}: 95% of corrections", percentile(corrections, 0.95), VISIBLE, "px")
        check("E1", f"{client.name}: visible jumps per monster per minute", sum(j > VISIBLE for j in jumps) / 98 / options.seconds * 60, 0.1, "")
        check("E2", f"{client.name}: seconds below 55 frames", sum(f < 55 for f in frames) / len(frames) * 100, 5, "%")
    if len(views) == 2:
        distances = differences_between_screens(*views)
        check("-", "comparisons missing from the test", max(0, 5000 - len(distances)), 0, "")
        print(f"      the same monster on both screens: median {percentile(distances, 0.5):.0f} pixels apart")
        check("E1", "the same monster on both screens, 95%", percentile(distances, 0.95), 2 * VISIBLE, "px")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
