"""Replaces methods of a mod in a running server and checks what they do afterwards.

usage: hot_test.py WORK_FOLDER [--world W.wld] [--port 18800]
"""
import argparse
import os
import re
import shutil
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "../tools"))
import hot
from harness import Bot, Server, wait_for
from perf_gate import check, results

SOURCE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "probes/HotProbe")
# What changes, and what the server should print and answer: CallsTiny, its sum, Complicated, total.
VERSIONS = {
    "body": (dict(tiny=3, complicated=2), "Updated", (30, 27, 102, 11)),
    "one back": (dict(tiny=1, complicated=2), "Updated", (10, 9, 102, 11)),
    "load": (dict(load=5), "ServerNeedsRestart", None),
    "member": (dict(member="private static int added = 1;"), "ServerNeedsRestart", None),
    "first": ({}, "Updated", (10, 9, 7, 6)),
}


def make(number, name):
    changes = VERSIONS[name][0]
    folder = f"{hot.WORK}/versions/{number}/HotProbe"
    shutil.rmtree(folder, ignore_errors=True)
    shutil.copytree(SOURCE, folder)
    with open(folder + "/HotProbe.cs") as file:
        text = file.read()
    for mark, value in changes.items():
        text = text.replace("/*member*/", value) if mark == "member" else re.sub(rf"/\*{mark}\*/1/\*\*/", str(value), text)
    with open(folder + "/HotProbe.cs", "w") as file:
        file.write(text)
    result = f"{hot.WORK}/versions/{number}/HotProbe.tmod"
    shutil.copyfile(hot.build("HotProbe", folder), result)
    return result


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18800)
    options = parser.parse_args()
    hot.prepare()
    files = {name: make(i, name) for i, name in enumerate(VERSIONS)}  # The last one is the unchanged mod.
    shutil.copyfile(files["first"], f"{options.work}/save2/Mods/HotProbe.tmod")
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    server = Server(options.work, options.world, options.port, ["HotReload", "HotProbe"], {})

    def printed():
        return [tuple(map(int, line.split("HOT ")[1].split())) for line in server.output().splitlines() if "HOT " in line]

    try:
        bot = Bot(options.port, "Watcher")
        check("H1", "the probe does not run", not wait_for(lambda: len(printed()) > 8, 30), 0, "")
        check("H1", "wrong values before any change", printed()[-1][1:5] != (10, 9, 7, 6), 0, "")
        last = printed()[-1]
        for name, (_, answer, values) in VERSIONS.items():
            answers = hot.publish(files[name], server.folder + "/save/HotReload")
            print(f"      {name}: " + "; ".join(a[3] for a in answers))
            check("H1", f"'{name}': unexpected answer", [a[2] for a in answers] != [answer], 0, "")
            time.sleep(1.5)
            now = printed()[-1]
            if values:
                check("H1", f"'{name}': wrong values {now[1:5]}", now[1:5] != values, 0, "")
                last = now
            check("H1", f"'{name}': the counter did not go on", now[0] < last[0] or now[0] % 30 != 0, 0, "")
            last = now
        check("H1", "players who lost the connection", bot.gone, 0, "")
    finally:
        server.stop()
    check("H1", "exceptions in the server output", server.output().count("Exception"), 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
