"""What later versions must not break: old worlds, settings, the public parts of the kits, and many places at once.

The samples in tests/samples were saved by earlier versions; they must open, and nothing may be lost. New ones are added with each release, old ones are never changed.
usage: base_test.py WORK_FOLDER [--world W.wld] [--port 18440] [--accept]     --accept writes down new saved keys and public parts
"""
import argparse
import glob
import os
import re
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

HERE = os.path.dirname(os.path.abspath(__file__))
MODS = ["PathKit", "PerfKit", "ActionKit", "CrowdKit", "MonsterKit", "ClassKit", "PlaceKit", "BaseProbe"]
NEAR = 14


class Visitor(Bot):
    def __init__(self, port, name):
        self.places = {}  # kind -> [messages, bytes]
        super().__init__(port, name)

    def handle_mod_packet(self, body):
        if self.mods and self.mods[body[0]] == "PlaceKit":
            one = self.places.setdefault(body[1], [0, 0])
            one[0] += 1
            one[1] += len(body) + 3
        else:
            super().handle_mod_packet(body)


def lines(path):
    if not os.path.exists(path):
        return []
    with open(path) as file:
        return file.read().split("\n")[:-1]


def is_inherited(line, after, bases):
    """A member that has moved to the base class can still be used in the same way, also by mods that are already compiled."""
    name, dot, member = line.partition(".")
    while dot and " " not in name and not member.startswith(".ctor") and name in bases:
        name = bases[name]
        if f"{name}.{member}" in after:
            return True
    return False


def compare(number, what, known, now, accept, may_grow):
    """Something written down earlier may only change on purpose."""
    before, after = set(lines(known)), set(lines(now))
    bases = dict(line.split(" in ")[0].split(" : ") for line in after if " : " in line)
    gone, new = sorted(line for line in before - after if not is_inherited(line, after, bases)), sorted(after - before)
    for line in gone[:15]:
        print(f"      gone: {line}")
    for line in new[:0 if may_grow else 15]:
        print(f"      new: {line}")
    if accept:
        os.makedirs(os.path.dirname(known), exist_ok=True)
        shutil.copy(now, known)
    else:
        check(number, what, len(gone) + (0 if may_grow else len(new)), 0, "")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18440)
    parser.add_argument("--accept", action="store_true")
    options = parser.parse_args()
    folder = os.path.abspath(f"{options.work}/base-{options.port}")
    for old in (folder, f"{options.work}/gate-{options.port}"):
        shutil.rmtree(old, ignore_errors=True)
    os.makedirs(folder)
    for sample in glob.glob(HERE + "/samples/*.nbt"):
        shutil.copy(sample, folder)
    server = Server(options.work, options.world, options.port, MODS, {"PlaceKit_PlaceKitConfig": {"MostPeople": 9999}}, variables={"BASE": folder})
    try:
        bot = Visitor(server.port, "Visitor")
        check("Y1", "no answer from the probe", not wait_for(lambda: os.path.exists(folder + "/report.txt") or bot.gone, 90), 0, "")
        bot.leave()
        late = Visitor(server.port, "Late")
        wait_for(lambda: False, 4)
        sent = sum(size for _, size in late.places.values())
        print(f"      a new player, messages by kind: {late.places}")
        check("Y10", "200 places, what a new player downloads", sent / 1024, 150, "KB")
        check("Y2", "a new player does not hear of all places", late.places.get(0, [0])[0] < 200, 0, "")
        check("Y2", "a new player gets details of far places", late.places.get(NEAR, [0])[0] > 25, 0, "")
        errors = server.output().replace("Exception normal", "").count("Exception")
        check("Y1", "errors on the server", errors, 0, "")
    finally:
        server.stop()
    for line in lines(folder + "/report.txt"):
        number, what, value, *rest = line.split("\t")
        if number == "info":
            print(f"      {what}: {value}")
        else:
            check(number, what, float(value), float(rest[0]), rest[1])
    compare("Y1", "saved keys changed without being written down (raise Version, then --accept)", HERE + "/samples/keys.txt", folder + "/keys.txt", options.accept, False)
    for path in sorted(glob.glob(folder + "/api-*.txt")):
        name = os.path.basename(path)
        compare("Y4", f"public parts of {name[4:-4]} that are gone", f"{HERE}/samples/{name}", path, options.accept, True)
    shutil.rmtree(folder, ignore_errors=True)
    print(f"{sum(results)} of {len(results)} passed")
    sys.exit(not all(results))


if __name__ == "__main__":
    main()
