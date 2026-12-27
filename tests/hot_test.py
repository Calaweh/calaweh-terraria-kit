"""Replaces methods of a mod in a running server and checks what they do afterwards.

usage: hot_test.py WORK_FOLDER [--world W.wld] [--port 18800]
"""
import argparse
import concurrent.futures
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
ADDED = {
    "member": """
	private int ticks;
	private static readonly Dictionary<string, int> prices = new() { ["a"] = 7, ["b"] = 8 };
	private readonly record struct Pair(int A, int B);
	private int Twice(int n) { ticks++; return n * 2; }
	private IEnumerable<int> Steps(int to) { for (int i = 0; i < to; i++) yield return i + updates * 0; }
	private int More(int n)
	{
		Func<int, int> twice = Twice; // A method of an object as a value.
		int all = 0;
		foreach (int step in Steps(4))
			all += twice(step) + n; // 0+2+4+6 + 4n
		Func<int> later = () => all + prices["a"]; // A lambda that keeps variables.
		return later() + new Pair(1, 2).B + new Box<string>("four").Size + (ticks > 3 ? 100 : 0) + (ticks == count / 30 * 4 ? 0 : 0);
	}""",
    "extra": ", More(1), Shape.All.Sum(s => s.Area()), ticks > 4 ? 1 : 0",
    "class": """
public class Box<T>(T content) { public int Size => content.ToString().Length; }
public abstract class Shape { public static readonly Shape[] All = { new Square(3), new Square(4) }; public abstract int Area(); }
public class Square(int side) : Shape { public override int Area() => side * side; }""",
    "override": """public override bool CanUseItem(Player player) { calls++; return !base.CanUseItem(player); }
	private int calls;""",
    "removed": "",
    "defaults": 5,
    "level": 11,
    "text": 9,
}
MORE = 12 + 4 + 7 + 2 + 4 + 100
# What changes, and what the server should print and answer: CallsTiny, its sum, Complicated, total; and the first values of Extra.
FIRST = (1, 1, 0, 1, 21, 1)
VERSIONS = {
    "body": (dict(tiny=3, complicated=2), "Updated", (30, 27, 102, 11), FIRST),
    "one back": (dict(tiny=1, complicated=2), "Updated", (10, 9, 102, 11), FIRST),
    "additions": (ADDED, "Updated", (10, 9, 7, 6), (5, 0, 1, 11, 31, 9, 3, MORE, 25, 1)),
    "additions and body": (dict(ADDED, tiny=3, level=12), "Updated", (30, 27, 7, 6), (5, 0, 1, 12, 32, 9, 4, MORE, 25, 1)),
    "load": (dict(load=5, member="private static int made = Printed(); private static int Printed() => 1;"), "Updated", (10, 9, 7, 6, 5), FIRST),
    "event": (dict(event=4), "Updated", (10, 9, 7, 6, 1, 4), FIRST),
    "new item": ({"class": 'public class Another : ModItem { public override string Texture => "Terraria/Images/Item_1"; }'}, "Updated", (10, 9, 7, 6, 1, 1), FIRST),
    "new prefix": ({"class": "public class Quick : ModPrefix;"}, "ServerNeedsRestart", None, None),
    "loading method": (dict(loading=2), "Updated", (10, 9, 7, 6, 1, 2), FIRST),
    "load again": (dict(amount=3, edit=4, answer=5, limit=6), "Updated", (10, 9, 7, 6), FIRST),
    "only a method": (dict(amount=3, edit=4, answer=5, limit=6, tiny=2), "Updated", (20, 18, 7, 6), FIRST),
    "load more": (dict(amount=2, more="On_WorldGen.UpdateWorld += orig => { orig(); more += 7; }; started = 8;", show=", first, started, friends.Count",
                       field='private int first = 9; private static int started; private readonly List<string> friends = new() { "a", "b" };'), "Updated", (10, 9, 7, 6), FIRST),
    "same again": (dict(amount=2, tiny=2, more="On_WorldGen.UpdateWorld += orig => { orig(); more += 7; }; started = 8;", show=", first, started, friends.Count",
                        field='private int first = 9; private static int started; private readonly List<string> friends = new() { "a", "b" };'), "Updated", (20, 18, 7, 6), FIRST),
    "load fails": (dict(amount=5, more='throw new InvalidOperationException("on purpose");'), "ServerNeedsRestart", None, None),
    "left event": (dict(more="Main.OnTickForThirdPartySoftwareOnly += Hear;"), "ServerNeedsRestart", None, None),
    "first": ({}, "Updated", (10, 9, 7, 6), FIRST),
}
# What class Loader prints: hook, edit, event, answer, table, tool, limit, more, times loaded; and added fields. Everything that is not here must stay as it was.
LOADS = {
    "load again": (3, 4, 1, 15, 4, 1, 6, 0, 2), "only a method": (3, 4, 1, 15, 4, 1, 6, 0, 2), "load more": (2, 1, 1, 11, 3, 1, 1, 7, 3, 9, 8, 2), "same again": (2, 1, 1, 11, 3, 1, 1, 7, 4, 9, 8, 2),
    "load fails": (2, 1, 1, 11, 3, 1, 1, 7, 6, 9, 8, 2), "first": (1, 1, 1, 11, 2, 1, 1, 0, 7),
}


def make(number, name):
    changes = dict(VERSIONS[name][0])
    folder = f"{hot.WORK}/versions/{number}/HotProbe"
    shutil.rmtree(folder, ignore_errors=True)
    shutil.copytree(SOURCE, folder)
    if "text" in changes:
        path = folder + "/Localization/en-US_Mods.HotProbe.hjson"
        with open(path) as file:
            text = file.read()
        with open(path, "w") as file:
            file.write(text.replace("Number: 1", f"Number: {changes.pop('text')}"))
    with open(folder + "/HotProbe.cs") as file:
        text = file.read()
    for mark, value in changes.items():
        if re.search(rf"/\*{mark}\*/.+/\*\*/", text):
            text = re.sub(rf"/\*{mark}\*/.+?/\*\*/", lambda _: str(value), text)
        else:
            assert f"/*{mark}*/" in text, mark
            text = text.replace(f"/*{mark}*/", value)
    with open(folder + "/HotProbe.cs", "w") as file:
        file.write(text)
    place = f"{hot.WORK}/versions/{number}/place"
    hot.write_targets(place)
    return hot.build("HotProbe", folder, place)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18800)
    options = parser.parse_args()
    hot.prepare()
    with concurrent.futures.ThreadPoolExecutor(3) as pool:
        files = dict(zip(VERSIONS, pool.map(make, range(len(VERSIONS)), VERSIONS)))  # The last one is the unchanged mod.
    shutil.copyfile(files["first"], f"{options.work}/save2/Mods/HotProbe.tmod")
    shutil.rmtree(f"{options.work}/gate-{options.port}", ignore_errors=True)
    server = Server(options.work, options.world, options.port, ["HotReload", "HotProbe"], {})

    def printed():
        return [tuple(map(int, line.split("HOT ")[1].split())) for line in server.output().splitlines() if "HOT " in line]

    def loader():
        return tuple(map(int, [line for line in server.output().splitlines() if "LOAD " in line][-1].split("LOAD ")[1].split()))

    def extra():
        return tuple(map(int, [line for line in server.output().splitlines() if "EXTRA " in line][-1].split("EXTRA ")[1].split()))

    try:
        bot = Bot(options.port, "Watcher")
        check("H1", "the probe does not run", not wait_for(lambda: len(printed()) > 8, 30), 0, "")
        check("H1", "wrong values before any change", printed()[-1][1:5] != (10, 9, 7, 6), 0, "")
        last, expected = printed()[-1], (1, 1, 1, 11, 2, 1, 1, 0, 1)
        for name, (_, answer, values, more) in VERSIONS.items():
            answers = hot.publish(files[name], server.folder + "/save/HotReload")
            print(f"      {name}: " + "; ".join(a[3] for a in answers))
            check("H1", f"'{name}': unexpected answer", [a[2] for a in answers] != [answer], 0, "")
            time.sleep(1.5)
            now, expected = printed()[-1], LOADS.get(name, expected)
            check("H3", f"'{name}': loaded wrongly {loader()}", loader() != expected, 0, "")
            if values:
                check("H1", f"'{name}': wrong values {now[1:5]}", now[1:len(values) + 1] != values, 0, "")
                last = now
                check("H1", f"'{name}': wrong values {extra()}", extra()[:len(more)] != more, 0, "")
            check("H1", f"'{name}': the counter did not go on", now[0] < last[0] or now[0] % 30 != 0, 0, "")
            last = now
        check("H1", "players who lost the connection", bot.gone, 0, "")
    finally:
        server.stop()
    check("H1", "exceptions in the server output", server.output().replace("InvalidOperationException: on purpose", "").count("Exception"), 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
