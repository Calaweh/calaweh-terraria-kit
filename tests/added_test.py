"""Adds a monster, an item, tiles, a wall and so on to running servers, saves the world, and opens it again with the finished mod.

usage: added_test.py WORK_FOLDER --world W.wld [--port 18810]
"""
import argparse
import concurrent.futures
import os
import re
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "../tools"))
import hot
from harness import Bot, Server, wait_for
from perf_gate import check, results

PROBES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "probes")
OVERRIDES = {"watcher": "public override void PostAI(NPC npc) => Seen++;", "guest": "public override void PostUpdate() => Count++;"}
FIRST = dict(tile="True", statue="True", solid="True", merge="True", drop="True", wall="True", stack="7", written="42", value="70", wood="2", life="1000", half="True", strength="3",
             loot="1", buffed="True", stone="True", name="True", visitor="True", **{"global": "True"}, guest="True", cost="2", perks="4/1/1", gauge="True", head="True", key="True", updates="1")
CHANGED = dict(life=600, strength=4, value=90, wood=5, solid="false", said=2, cost=3)
SECOND = dict(FIRST, life="600", strength="4", value="90", wood="5", solid="False", cost="3")
VERSIONS = {"first": {}, "second": CHANGED}
hot.NEEDS["HotProbe"] = ("ClassKit",)


def make(name):
    folder = f"{hot.WORK}/versions/added-{name}/HotProbe"
    shutil.rmtree(folder, ignore_errors=True)
    shutil.copytree(PROBES + "/HotProbe", folder)
    for path, before, after in ((folder + "/HotProbe.csproj", "</Project>", '<ItemGroup><Reference Include="$(ClassKitPath)" /></ItemGroup></Project>'), (folder + "/build.txt", "version", "modReferences = ClassKit\nversion")):
        with open(path) as file:
            text = file.read()
        with open(path, "w") as file:
            file.write(text.replace(before, after))
    place = f"{hot.WORK}/versions/added-{name}/place"
    hot.write_targets(place)
    os.makedirs(place + "/save/Mods", exist_ok=True)
    shutil.copyfile(f"{hot.WORK}/save/Mods/ClassKit.tmod", place + "/save/Mods/ClassKit.tmod")
    if name == "base":  # The mod as it is before anything is added.
        return hot.build("HotProbe", folder, place)
    with open(folder + "/HotProbe.cs") as file:
        text = file.read()
    for mark, value in OVERRIDES.items():
        assert f"/*{mark}*/" in text, mark
        text = text.replace(f"/*{mark}*/", value)
    with open(folder + "/HotProbe.cs", "w") as file:
        file.write(text)
    with open(PROBES + "/HotAdded/Added.cs") as file:
        text = file.read()
    for mark, value in VERSIONS[name].items():
        text, count = re.subn(rf"/\*{mark}\*/.+?/\*\*/", str(value), text)
        assert count == 1, mark
    with open(folder + "/Added.cs", "w") as file:
        file.write(text)
    return hot.build("HotProbe", folder, place)


def values(server, since=0):
    """What the probe printed last, after `since` complete reports."""
    reports = server.output().split("ADDED end")[:-1]
    if len(reports) <= since:
        return {}
    return dict(line.split("ADDED ")[1].split(" ", 1) for line in reports[-1].splitlines() if "ADDED " in line and line.count(" ") >= 2)


def compare(server, title, expected):
    count = server.output().count("ADDED end")
    wait_for(lambda: server.output().count("ADDED end") > count + 2, 15)
    now = values(server, count)
    wrong = {name: now.get(name) for name, value in expected.items() if now.get(name) != value}
    check("H2", f"{title}: wrong values {wrong or ''}", len(wrong), 0, "")
    return now


def update(server, title, file):
    answers = hot.publish(file, server.folder + "/save/HotReload")
    print(f"      {title}: " + "; ".join(a[3] for a in answers))
    check("H2", f"{title}: unexpected answer", [a[2] for a in answers] != ["Updated"], 0, "")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18810)
    options = parser.parse_args()
    hot.prepare()
    # Its own folder of mods, because hot_test.py uses the same names at the same time.
    work = f"{options.work}/added-{options.port}"
    shutil.rmtree(work, ignore_errors=True)
    os.makedirs(work + "/save2/Mods")
    os.symlink(options.work + "/tml-run", work + "/tml-run")
    for mod in ("HotReload", "ClassKit"):
        shutil.copyfile(f"{options.work}/save2/Mods/{mod}.tmod", f"{work}/save2/Mods/{mod}.tmod")

    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        builds = pool.map(make, VERSIONS)
        shutil.copyfile(make("base"), work + "/save2/Mods/HotProbe.tmod")
        servers = pool.map(lambda port: Server(work, options.world, port, ["HotReload", "ClassKit", "HotProbe"], {}), (options.port, options.port + 1))
        files, (server, late) = dict(zip(VERSIONS, builds)), servers
    try:
        bot, _ = Bot(options.port, "Watcher"), Bot(options.port + 1, "Watcher")  # An empty server stands still.
        update(server, "new things", files["first"])
        first = compare(server, "new things", FIRST)
        update(server, "changed again", files["second"])
        second = compare(server, "changed again", dict(SECOND, stone="False"))  # Projectiles of the old version disappear.
        check("H2", "the numbers changed", first.get("numbers") != second.get("numbers"), 0, "")
        check("H2", "the monster forgot its age", int(second.get("age", 0)) < int(first.get("age", 1)), 0, "")
        server.command("sayhot")
        check("H2", "the new command does not answer", not wait_for(lambda: "SAID 2" in server.output(), 5), 0, "")
        check("H2", "players who lost the connection", bot.gone, 0, "")

        update(late, "another server", files["second"])
        other = compare(late, "another server", dict(SECOND, statue="False"))  # Here the tile was never solid, so nothing can stand on it.
        check("H2", "another server chose other numbers", other.get("numbers") != second.get("numbers"), 0, "")
    finally:
        with concurrent.futures.ThreadPoolExecutor(2) as pool:
            list(pool.map(Server.stop, (server, late)))
    for each in (server, late):
        check("H2", "exceptions in the server output", each.output().count("Exception"), 0, "")

    # The same world with the finished mod, without HotReload.
    shutil.copyfile(files["second"], work + "/save2/Mods/HotProbe.tmod")
    saved = work + "/saved"
    os.makedirs(saved)
    for extension in ("wld", "twld"):
        shutil.copyfile(f"{server.folder}/worlds/w.{extension}", f"{saved}/w.{extension}")
    final = Server(work, saved + "/w.wld", options.port + 2, ["ClassKit", "HotProbe"], {})
    try:
        Bot(options.port + 2, "Watcher")
        real = compare(final, "after a normal start", SECOND)
        print("      temporary numbers", second.get("numbers"), "real numbers", real.get("numbers"))
        check("H2", "the numbers are still temporary", real.get("numbers") == second.get("numbers"), 0, "")
    finally:
        final.stop()
    check("H2", "exceptions in the server output", final.output().count("Exception"), 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
