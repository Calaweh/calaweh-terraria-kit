#!/usr/bin/env python3
"""Runs the tests by importance. The git hooks call this; it can also be started by hand.

usage: run.py commit          what is about to be committed: seconds for documents, about two minutes for code
       run.py later           the slower tests for everything committed since they last passed. Once for several commits
       run.py full [COMMIT]   everything that needs no person. Git starts it in the background after every 10th commit
       run.py only TEST [...] these tests with the last commit, for example on the computers of GitHub. Nothing is recorded
       run.py list            all tests with their level
       run.py status          the result of the last full run

A speed limit that is missed while the computer is busy is "not measured": it does not stop a commit, but no version is tagged with it.
A test is not repeated for files with which it has passed, except in a full run.
The tests use a copy of the committed files, so you can go on working. Everything temporary is in /tmp/terraria-tests (TEST_WORK).
Needs the .NET 8 SDK in ~/.dotnet, and tModLoader and Subworld Library from Steam (see tools/hot.py) or tools/download.py.
"""
import collections
import concurrent.futures
import fcntl
import glob
import hashlib
import json
import os
import re
import shutil
import signal
import subprocess
import sys
import threading
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WORK = os.environ.get("TEST_WORK", "/tmp/terraria-tests")
COPY = WORK + "/project"  # The files being tested.
WORLD = WORK + "/world/w.wld"
FULL_EVERY = 10  # Commits.
RARE_EVERY = 50
MEMORY = 4.5  # GB for all tests that run at the same time.

Test = collections.namedtuple("Test", "name level memory areas command")
TRAVEL, MONSTERS, HOT, CLASSES, SEATS, PLACES, WAYS = "mods/WorldTravel/", "mods/MonsterKit/", "mods/HotReload/", "mods/ClassKit/", "mods/Infuser/", "mods/PlaceKit/", "mods/PathKit/"
EVERYTHING = ("mods/PerfKit/", "mods/BigWorld/", "tests/harness.py", "tests/run.py")  # All other tests depend on these.
# Level "commit": runs before a commit that touches one of the areas, and in every full run. Level "later": the same, but for several commits together.
# Level "full": only in full runs.
# Level "rare": in a full run when the last time is long ago. The result is written down, but it refuses nothing.
# The longest come first, so that the rest fits beside them. Tests of the level "full" measure speed or traffic, so they run one at a time.
TESTS = [
    Test("trace", "commit", 0, ("",), "{python} tools/trace.py"),
    Test("inside", "commit", 0, ("mods/", "tools/inside.py", "docs/guides/PORTING.md"), "{python} tools/inside.py"),  # GA9
    Test("language", "commit", 0, ("",), "{python} tests/language_test.py"),
    Test("judge", "commit", 0, ("tests/judge_test.py",), "{python} tests/judge_test.py"),
    Test("base", "commit", 1.7, (PLACES, WAYS, "mods/ActionKit/", "mods/ClassKit/", "mods/CrowdKit/", "mods/MonsterKit/", "mods/PerfKit/", "tests/base_test.py", "tests/samples/", "tests/probes/BaseProbe/"), "{python} tests/base_test.py {work} --world {world} --port 18440"),
    Test("unit", "commit", 0.5, ("mods/WindowKit/", "mods/", "tests/MonsterKit.Tests/", "tools/MonsterKit.Training/"), "cd tests/MonsterKit.Tests && dotnet run -p:FnaPath={work}/tModLoader/Libraries/FNA/1.0.0/FNA.dll"),
    Test("machine", "later", 1.7, (TRAVEL, "tests/machine_test.py", "tests/probes/MachineProbe/"), "{python} tests/machine_test.py {work} --world {world} --port 18900"),
    Test("height", "later", 2.8, (TRAVEL, "tests/height_test.py", "tests/probes/HeightProbe/"), "{python} tests/height_test.py {work} --world {world} --port 18500"),
    Test("classes", "commit", 1.7, (CLASSES, "tests/class_test.py", "tests/probes/ClassProbe/"), "{python} tests/class_test.py {work} --world {world} --port 18300"),
    Test("seats", "commit", 1.7, ("mods/WindowKit/", SEATS, CLASSES, "tests/seat_test.py", "tests/probes/SeatProbe/"), "{python} tests/seat_test.py {work} --world {world} --port 18320"),
    Test("ways", "commit", 0.8, (WAYS, MONSTERS, "tests/way_test.py", "tests/probes/MonsterProbe/"), "{python} tests/way_test.py {work} --world {world} --port 18740"),
    Test("places", "commit", 1.7, ("mods/WindowKit/", PLACES, WAYS, "tests/place_test.py", "tests/probes/PlaceProbe/"), "{python} tests/place_test.py {work} --world {world} --port 18340"),
    Test("villages", "commit", 1.7, (TRAVEL, PLACES, WAYS, MONSTERS, "tests/village_test.py", "tests/probes/VillageProbe/"), "{python} tests/village_test.py {work} --world {world} --port 18360"),
    Test("deep", "later", 1.7, (TRAVEL, PLACES, WAYS, "tests/deep_test.py", "tests/probes/VillageProbe/"), "{python} tests/deep_test.py {work} --world {world} --port 18390"),
    Test("economy", "later", 1.7, (TRAVEL, PLACES, WAYS, "tests/deep_test.py", "tests/probes/VillageProbe/"), "{python} tests/deep_test.py {work} --world {world} --port 18395 --part economy"),
    Test("ruin", "later", 1.7, (TRAVEL, PLACES, WAYS, "tests/deep_test.py", "tests/probes/VillageProbe/"), "{python} tests/deep_test.py {work} --world {world} --port 18398 --part ruin"),
    Test("cycle", "later", 1.7, (TRAVEL, PLACES, WAYS, "tests/deep_test.py", "tests/probes/VillageProbe/"), "{python} tests/deep_test.py {work} --world {world} --port 18397 --part cycle"),
    Test("world", "later", 2.2, ("mods/WorldKit/", "tests/world_test.py", "tests/probes/WorldProbe/"), "{python} tests/world_test.py {work} --world {world} --port 18450"),
    Test("voyage", "later", 2.2, ("mods/WorldKit/", "mods/WorldTravel/", "tests/voyage_test.py", "tests/probes/VillageProbe/Voyages.cs"), "{python} tests/voyage_test.py {work} --world {world} --port 18480"),
    Test("lands", "later", 2.6, (PLACES, WAYS, "mods/WorldKit/", "mods/WorldTravel/", "tests/lands_test.py", "tests/probes/VillageProbe/"), "{python} tests/lands_test.py {work} --world {world} --port 18460"),
    Test("walls", "later", 0.5, ("tests/wall_test.py", "tests/probes/WallProbe/"), "{python} tests/wall_test.py {work} --world {world} --port 18520"),
    Test("raided", "later", 1.7, (TRAVEL, PLACES, WAYS, "tests/village_test.py", "tests/probes/VillageProbe/"), "{python} tests/village_test.py {work} --world {world} --port 18370 --events"),
    Test("renewed", "commit", 1.0, (TRAVEL, PLACES, WAYS, "tests/village_test.py", "tests/probes/VillageProbe/"), "{python} tests/village_test.py {work} --world {world} --port 18380 --renew"),
    Test("biomes", "commit", 1.0, ("mods/BiomeKit/", "mods/ActionKit/", "mods/PlaceKit/Calls.cs", WAYS, "tests/biome_test.py", "tests/probes/BiomeProbe/"), "{python} tests/biome_test.py {work} --world {world} --port 18930"),
    Test("crowds", "later", 1.2, ("mods/CrowdKit/", WAYS, "tests/crowd_test.py", "tests/probes/CrowdProbe/"), "{python} tests/crowd_test.py {work} --world {world} --port 18850"),
    Test("actions", "commit", 1.2, (WAYS, "mods/ActionKit/", "tests/action_test.py", "tests/probes/ActionProbe/"), "{python} tests/action_test.py {work} --world {world} --port 18860"),
    Test("digger", "commit", 1.0, (WAYS, MONSTERS, "mods/ActionKit/", "tests/digger_test.py", "tests/probes/DiggerProbe/"), "{python} tests/digger_test.py {work} --world {world} --port 18870"),
    Test("flag", "commit", 1.0, (PLACES, WAYS, "mods/ActionKit/", "tests/flag_test.py", "tests/probes/FlagProbe/"), "{python} tests/flag_test.py {work} --world {world} --port 18880"),
    Test("work", "later", 3.5, (PLACES, WAYS, "tests/work_test.py", "tests/probes/WorkProbe/"), "{python} tests/work_test.py {work} --world {world} --port 18840"),
    Test("hot", "later", 1.8, (HOT, "tests/hot_test.py", "tests/probes/HotProbe/", "tools/hot.py"), "{python} tests/hot_test.py {work} --world {world} --port 18800"),
    Test("added", "later", 3, (HOT, CLASSES, "tests/added_test.py", "tests/probes/HotProbe/", "tests/probes/HotAdded/", "tools/hot.py"), "{python} tests/added_test.py {work} --world {world} --port 18810"),
    Test("boats", "commit", 1.7, (TRAVEL, "tests/boat_world_test.py"), "{python} tests/boat_world_test.py {work} --port 18600 --seeds gear1"),
    Test("leave", "later", 1.7, (TRAVEL, "tests/leave_test.py", "tests/netsim.py"), "{python} tests/leave_test.py {work} --world {world} --port 18400 --rounds 2"),
    Test("rejoin", "later", 1.7, (TRAVEL, "tests/rejoin_test.py"), "{python} tests/rejoin_test.py {work} --world {world} --port 18420"),
    Test("steady", "later", 1.7, (TRAVEL, "tests/rejoin_test.py"), "{python} tests/rejoin_test.py {work} --world {world} --port 18425 --steady"),
    Test("twins", "commit", 0.8, (MONSTERS, "tests/tactic_test.py", "tests/probes/MonsterProbe/"), "{python} tests/tactic_test.py {work} MageTwins 2 --world {world} --port 18700"),
    Test("raid", "commit", 0.8, (MONSTERS, WAYS, "tests/tactic_test.py", "tests/probes/MonsterProbe/"), "{python} tests/tactic_test.py {work} GoblinRaid 5 --world {world} --port 18710"),
    Test("warned", "later", 0.8, (MONSTERS, "tests/tactic_test.py", "tests/probes/MonsterProbe/"), "{python} tests/tactic_test.py {work} GoblinRaid 5 --world {world} --port 18720 --leave"),
    Test("groups", "later", 0.8, (MONSTERS, "tests/group_test.py", "tests/probes/MonsterProbe/"), "{python} tests/group_test.py {work} --world {world} --port 18730"),
    Test("netsim", "full", 0.1, (), "{python} tests/netsim.py"),
    Test("speed", "full", 1, (), "{python} tests/perf_gate.py {work} --world {world} --port 17900"),
    Test("first", "full", 1.7, (), "{python} tests/first_test.py {work} --world {world} --port 18430"),
    Test("bad-net", "full", 2, (), "{python} tests/multiplayer_test.py {work} --world {world} --port 18200 --players 8"),
    Test("crowd", "rare", 2, (), "{python} tests/multiplayer_test.py {work} --world {world} --port 18210"),
    Test("gen", "rare", 3.5, (), "{python} tests/gen_test.py {work}"),
]
QUICK = ("trace", "unit")  # On a branch such as work/npc. Everything else runs when it is merged into main.
# These need a person, two real games, or a big world: before a big release, by hand.
BY_HAND = ("tests/client_test.py", "tests/load_test.py", "tests/travel_test.py")
MODS = {"PerfKit": "", "PathKit": "", "WindowKit": "", "WorldKit": "", "MonsterKit": "ActionKit", "WorldTravel": "PlaceKit WorldKit", "HotReload": "", "HotProbe": "", "ClassKit": "", "BigWorld": "PerfKit", "MonsterProbe": "MonsterKit", "MachineProbe": "WorldTravel", "HeightProbe": "WorldTravel", "ClassProbe": "ClassKit", "GenProbe": "", "Infuser": "ClassKit WindowKit", "SeatProbe": "Infuser", "PlaceKit": "ActionKit WindowKit", "PlaceProbe": "PlaceKit WindowKit", "BaseProbe": "PlaceKit", "WorldProbe": "WorldKit", "VillageProbe": "WorldTravel", "WorkProbe": "PlaceKit", "BiomeKit": "ActionKit", "BiomeProbe": "BiomeKit PlaceKit", "CrowdKit": "PathKit", "CrowdProbe": "CrowdKit", "ActionKit": "PathKit", "ActionProbe": "ActionKit", "DiggerProbe": "MonsterKit", "FlagProbe": "PlaceKit", "WallProbe": ""}


def git(*arguments, **options):
    return subprocess.run(["git", "-C", ROOT, *arguments], check=True, capture_output=True, text=True, **options).stdout.strip()


GIT = git("rev-parse", "--absolute-git-dir")
SHARED = git("rev-parse", "--path-format=absolute", "--git-common-dir")  # The same for all branches and folders.
RESULTS = SHARED + "/full-checks.json"
PASSED = SHARED + "/passed-tests.json"  # Test -> what it has passed with.
REFERENCE = SHARED + "/reference.json"  # The shortest time that this computer has needed for a fixed piece of work.
SLOW = 1.4  # So many times longer means that something else takes the computer.
TIME = r" (ms|us|s) +limit|\(p99 is [\d.]+ ms\)"  # A line about a time that was too long.
TOOLS = ("tests/perf_gate.py", "tests/netsim.py", "tools/hot.py", "tools/download.py")  # What the tests use besides their areas.


def load_results():
    if not os.path.exists(RESULTS):
        return []
    with open(RESULTS) as file:
        return json.load(file)


def load_passed():
    if not os.path.exists(PASSED):
        return {}
    with open(PASSED) as file:
        return json.load(file)


def fingerprints(commit):
    """Test -> a number for all files that can change its result, in the commit or in what is about to be committed."""
    listing = git("ls-tree", "-r", commit) if commit else git("ls-files", "-s")
    files = [line.split("\t", 1)[::-1] for line in listing.splitlines()]
    shared = ("mods/", *TOOLS, *(path for path in EVERYTHING if path != "tests/run.py"))
    result = {}
    for item in TESTS:
        used = sorted(path + " " + re.search(r"[0-9a-f]{40}", mark)[0] for path, mark in files if path.startswith(shared + item.areas))
        result[item.name] = hashlib.sha256("\n".join([item.command, *used]).encode()).hexdigest()
    return result


def waiting():
    """The tests that have not passed yet with the last commit."""
    marks, passed = fingerprints("HEAD"), load_passed()
    return [item for item in TESTS if item.level in ("commit", "later") and marks[item.name] not in passed.get(item.name, [])]


def take_copy(commit):
    """Copies the commit, or what is about to be committed, and keeps what the compiler can use again."""
    new = COPY + ".new"
    shutil.rmtree(new, ignore_errors=True)
    os.makedirs(new)
    if commit:
        archive = subprocess.run(["git", "-C", ROOT, "archive", commit], check=True, capture_output=True).stdout
        subprocess.run(["tar", "-x", "-C", new], input=archive, check=True)
    else:
        git("checkout-index", "--all", f"--prefix={new}/")
    for folder in ("bin", "obj"):
        old = f"{COPY}/tests/MonsterKit.Tests/{folder}"
        if os.path.exists(old):
            os.makedirs(new + "/tests/MonsterKit.Tests", exist_ok=True)  # Older commits do not have it.
            os.rename(old, f"{new}/tests/MonsterKit.Tests/{folder}")
    shutil.rmtree(COPY, ignore_errors=True)
    os.rename(new, COPY)


def source(mod):
    return f"{COPY}/tests/probes/{mod}" if mod.endswith("Probe") else f"{COPY}/mods/{mod}"


def build_mods(hot):
    """Compiles the mods that changed since the last time."""
    def depth(mod):
        return max((1 + depth(need) for need in MODS[mod].split()), default=0)

    marks = {}
    for mod, needs in sorted(MODS.items(), key=lambda item: depth(item[0])):  # What others need comes first.
        digest = hashlib.sha256("".join(marks[need] for need in needs.split()).encode())
        for path in sorted(glob.glob(source(mod) + "/**", recursive=True)):
            if os.path.isfile(path):
                digest.update(os.path.relpath(path, COPY).encode())
                with open(path, "rb") as file:
                    digest.update(file.read())
        marks[mod] = digest.hexdigest()

    def build(mod):
        mark = f"{WORK}/built-{mod}"
        if os.path.exists(mark) and os.path.exists(f"{WORK}/save/Mods/{mod}.tmod"):
            with open(mark) as file:
                if file.read() == marks[mod]:
                    return
        hot.build(mod, source(mod))
        with open(mark, "w") as file:
            file.write(marks[mod])

    for level in sorted({depth(mod) for mod in MODS}):  # What others need comes first.
        with concurrent.futures.ThreadPoolExecutor(4) as pool:
            list(pool.map(build, [mod for mod in MODS if depth(mod) == level]))


def make_world():
    if os.path.exists(WORLD):
        return
    from boat_world_test import MODS as ALL
    from harness import Server
    for _ in range(2):  # The game gives a new world its number when it is opened for the second time.
        server = Server(WORK, None, 18990, ALL, {})
        server.stop()
    os.makedirs(os.path.dirname(WORLD), exist_ok=True)
    for extension in ("twld", "wld"):
        shutil.copy(f"{server.folder}/worlds/w.{extension}", WORLD[:-3] + extension)


def missed(lines):
    """The lines that say what is wrong."""
    return [line for line in lines if re.search(r"\bFAIL\b", line)]


def only_times(lines, extra=""):
    """Whether the test has run to its end and nothing but times were too long. A crash or a lost thing is never that."""
    wrong = missed(lines)
    ended = bool(lines) and re.match(r"(PASS|FAIL)\b|\d+ of \d+ passed", lines[-1]) and not any(line.startswith("Traceback") for line in lines)
    return bool(wrong) and bool(ended) and all(re.search(TIME + extra, line) for line in wrong)


def work_time():
    """Milliseconds for a fixed piece of work, the middle one of several."""
    times = []
    for _ in range(15):
        start, total = time.perf_counter(), 0
        for i in range(200_000):
            total += i * i
        times.append((time.perf_counter() - start) * 1000)
    return sorted(times)[len(times) // 2]


def busy():
    """Why times cannot be measured now, or None."""
    try:
        import hot
        if hot.game_is_running():  # Windows does not show its load to Linux.
            return "a game is running"
    except (ImportError, OSError):
        pass  # No Windows here.
    now, best = work_time(), None
    if os.path.exists(REFERENCE):
        with open(REFERENCE) as file:
            best = json.load(file)
    if best is None or now < best:
        with open(REFERENCE, "w") as file:
            json.dump(now, file)
        return None
    return f"the computer is {now / best:.1f} times slower than it can be" if now > best * SLOW else None


def run_tests(tests, unmeasured):
    """Returns {name: (passed, seconds, attempt)}, and fills in the names of those whose times could not be measured."""
    results, free, changed, again = {}, [MEMORY], threading.Condition(), []
    environment = {name: value for name, value in os.environ.items() if not name.startswith("GIT_")}

    def run(test, attempt=1):
        with changed:
            changed.wait_for(lambda: free[0] >= test.memory)
            free[0] -= test.memory
        start, log = time.time(), f"{WORK}/logs/{test.name}{'-2' if attempt > 1 else ''}.txt"
        command = test.command.format(python=sys.executable, work=WORK, world=WORLD)
        with open(log, "w") as file:
            code = subprocess.run(["bash", "-c", command], cwd=COPY, env=dict(environment, GIT_DIR=GIT) if test.name in ("trace", "judge") else environment, stdin=subprocess.DEVNULL, stdout=file, stderr=subprocess.STDOUT).returncode
        with changed:
            free[0] += test.memory
            changed.notify_all()
        seconds = round(time.time() - start)
        with open(log, errors="replace") as file:
            lines = file.read().splitlines()
        print(f"  {'passed' if code == 0 else 'missed' if test.level == 'rare' else 'FAILED'}  {test.name:8} {seconds:4} s" + (" (second try)" if attempt > 1 else ""), flush=True)
        if code:
            print("\n".join("      " + line for line in [line for line in lines if "FAIL" in line or "rror" in line][:12] or lines[-12:]))
            print("      everything: " + log, flush=True)
            # Only for speed and traffic, because the computer may have been busy. A lost connection is never a coincidence.
            if attempt == 1 and test.level == "full" and only_times(lines, r"| KB/s +limit"):
                return run(test, 2)
            if attempt == 1 and test.level in ("commit", "later") and only_times(lines):
                again.append(test)  # Alone, when the others have ended. The limits stay the same.
            elif only_times(lines) and (why := busy()):
                print(f"  not measured: {test.name}, because {why}", flush=True)
                unmeasured.add(test.name)
        results[test.name] = code == 0, seconds, attempt

    os.makedirs(WORK + "/logs", exist_ok=True)
    with concurrent.futures.ThreadPoolExecutor(8) as pool:
        list(pool.map(run, [test for test in tests if test.level in ("commit", "later")]))
    for test in again:
        run(test, 2)
    for test in tests:
        if test.level not in ("commit", "later"):
            run(test)
    return results


def lock(level):
    """Only one run at a time. A commit stops a full run, because a person is waiting; the full run starts again after the commit."""
    os.makedirs(WORK, exist_ok=True)
    file = open(WORK + "/lock", "a+")
    try:
        fcntl.flock(file, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        file.seek(0)
        other = file.read().split()
        if level == "commit" and other[1:] in (["full"], ["later"]):
            print(f"  stopping the {other[1]} run in the background", flush=True)
            os.killpg(int(other[0]), signal.SIGTERM)
        else:
            print("  waiting for another run to end", flush=True)
        fcntl.flock(file, fcntl.LOCK_EX)
    file.truncate(0)
    file.write(f"{os.getpid()} {level}")
    file.flush()
    return file


def choose(level):
    if level == "full":
        last = next((r["commit"] for r in reversed(load_results()) if "crowd" in r["tests"]), None)
        rare = not last or int(git("rev-list", "--count", f"{last}..HEAD")) >= RARE_EVERY
        return [test for test in TESTS if test.level != "rare" or rare]
    if level == "later":
        return waiting()
    # The first commit has nothing to compare with, so --cached alone would fail there.
    changed = git("diff", "--cached", "--name-only", "--no-renames").splitlines()
    names = QUICK if git("branch", "--show-current").startswith("work/") else [test.name for test in TESTS]
    return [test for test in TESTS if test.level == "commit" and test.name in names and any(path.startswith(test.areas + (EVERYTHING if test.name != "unit" else ())) for path in changed)]


def test(level, commit=None, names=None):
    tests = [test for test in TESTS if test.name in names] if names else choose(level)
    held = lock(level)
    start = time.time()
    marks, before = fingerprints(commit), load_passed()
    if level == "commit":
        known = [test.name for test in tests if test.name != "trace" and marks[test.name] in before.get(test.name, [])]
        if known:
            print("  passed before with the same files: " + ", ".join(known), flush=True)
        tests = [test for test in tests if test.name not in known]
    print(f"== {level}: " + (", ".join(test.name for test in tests) or "nothing to test"), flush=True)
    take_copy(commit)
    if any(test.memory for test in tests):
        sys.path[:0] = [COPY + "/tools", COPY + "/tests"]
        dotnet = os.path.expanduser("~/.dotnet")
        os.environ.update(PATH=dotnet + ":" + os.environ["PATH"], DOTNET_ROOT=dotnet, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", NUGET_PACKAGES=WORK + "/nuget", DOTNET_CLI_HOME=WORK + "/home", HOT_WORK=WORK)
        import hot
        hot.prepare()
        if not os.path.lexists(WORK + "/save2"):  # The names that the tests expect.
            os.symlink("save", WORK + "/save2")
            os.symlink("tModLoader", WORK + "/tml-run")
        for old in glob.glob(WORK + "/gate-*"):
            shutil.rmtree(old)
        if any(test.memory and test.name != "unit" for test in tests):
            build_mods(hot)
            make_world()
            print(f"  prepared in {time.time() - start:.0f} s", flush=True)
    unmeasured = set()
    results = run_tests(tests, unmeasured)
    if level != "only":
        after = load_passed()
        for name, result in results.items():
            if result[0]:
                after[name] = [mark for mark in after.get(name, []) if mark != marks[name]][-4:] + [marks[name]]
        with open(PASSED + ".new", "w") as file:
            json.dump(after, file, indent=1)
        os.replace(PASSED + ".new", PASSED)
    counted = [test.name for test in tests if test.level != "rare"]
    passed = all(results[name][0] for name in counted)
    goes_on = passed or level != "full" and all(results[name][0] or name in unmeasured for name in counted)
    verdict = "everything passed" if passed else "passed, but times were not measured" if goes_on else "FAILED"
    print(f"== {verdict} after {time.time() - start:.0f} s", flush=True)
    if level == "full":
        entry = {"commit": commit, "tree": git("rev-parse", commit + "^{tree}"), "passed": passed, "time": time.strftime("%Y-%m-%d %H:%M"), "tests": results, "unmeasured": sorted(unmeasured)}
        with open(RESULTS + ".new", "w") as file:
            json.dump((load_results() + [entry])[-50:], file, indent=1)
        os.replace(RESULTS + ".new", RESULTS)
    held.close()
    return goes_on


def only_unmeasured(entry):
    """Whether a full run missed nothing but times while the computer was busy."""
    return all(result[0] or name in entry.get("unmeasured", ()) or name == "crowd" for name, result in entry["tests"].items())


def after_commit():
    """Starts a full run in the background when enough commits have passed, or when the last one failed."""
    if git("branch", "--show-current").startswith("work/"):
        return
    if names := [item.name for item in waiting()]:
        print(f"Not tested yet: {', '.join(names)}. Run: tests/run.py later")
    last = next((r for r in reversed(load_results()) if subprocess.run(["git", "-C", ROOT, "merge-base", "--is-ancestor", r["commit"], "HEAD"], capture_output=True).returncode == 0), None)
    count = int(git("rev-list", "--count", f"{last['commit']}..HEAD" if last else "HEAD"))
    if last and only_unmeasured(last) and count < FULL_EVERY:  # Another run at once would be no better.
        return
    if not last and count < FULL_EVERY:
        return
    environment = {name: value for name, value in os.environ.items() if not name.startswith("GIT_")}
    with open(GIT + "/full-check.log", "w") as log:
        subprocess.Popen([sys.executable, os.path.abspath(__file__), "full", git("rev-parse", "HEAD")], env=environment, start_new_session=True, stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT)
    print(f"The full check runs in the background. Result: {sys.argv[0]} status")


def may_tag(commit):
    """A version may only be delivered when exactly these files passed a full run."""
    tree = git("rev-parse", commit + "^{tree}")
    if any(r["tree"] == tree and r["passed"] for r in load_results()):
        return True
    print(f"No full check of {commit[:7]} has passed yet. Run: tests/run.py full", file=sys.stderr)
    return False


def main(arguments):
    level = arguments[0] if arguments else ""
    if level == "commit":
        last = (load_results() or [None])[-1]
        if last and only_unmeasured(last) and not last["passed"]:
            print(f"!! The last full check ({last['commit'][:7]}) could not measure: " + ", ".join(last["unmeasured"]))
        elif last and not last["passed"]:
            print(f"!! The last full check ({last['commit'][:7]}) FAILED: " + ", ".join(n for n, r in last["tests"].items() if not r[0] and n != "crowd"))
        return test(level)
    if level == "later":
        return test(level, git("rev-parse", "HEAD"))
    if level == "full":
        return test(level, git("rev-parse", arguments[1] if len(arguments) > 1 else "HEAD"))
    if level == "only":
        unknown = set(arguments[1:]) - {item.name for item in TESTS}
        if unknown or len(arguments) < 2:
            raise SystemExit("Unknown test: " + ", ".join(unknown))
        return test(level, git("rev-parse", "HEAD"), arguments[1:])
    if level == "after-commit":
        return after_commit() or True
    if level == "may-tag":
        return may_tag(arguments[1])
    if level == "list":
        for item in TESTS:
            print(f"{item.level:7} {item.name:8} {', '.join(item.areas)}")
        print("by hand " + ", ".join(BY_HAND))
        return True
    if level == "status":
        for entry in load_results()[-1:]:
            print(f"{entry['time']} {entry['commit'][:7]} {'passed' if entry['passed'] else 'not measured' if only_unmeasured(entry) else 'FAILED'}")
            for name, (ok, seconds, attempt) in entry["tests"].items():
                print(f"  {'passed' if ok else 'not measured' if name in entry.get('unmeasured', ()) else 'FAILED'}  {name:8} {seconds:4} s" + (" (second try)" if attempt > 1 else ""))
        return True
    raise SystemExit(__doc__)


if __name__ == "__main__":
    sys.exit(0 if main(sys.argv[1:]) else 1)
