"""Builds a mod and hands it to the running game through the HotReload mod. When the game is closed, the mod is installed in the usual way.

usage: hot.py [--start] [--watch] [MOD ...]      for example: hot.py --start --watch MonsterKit
  without MOD: all mods of this project that are switched on in the game
  --start: starts the game through Steam and goes straight into the world you played last
  --watch: stays, and hands over a mod every time you save one of its files. Ctrl+C ends it
Needs the .NET 8 SDK in ~/.dotnet, and tModLoader and Subworld Library from Steam or from download.py. The first build after a restart of the computer takes longer, because tModLoader is copied to memory.
"""
import argparse
import glob
import json
import os
import shutil
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import extract_dll

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STEAM = os.environ.get("STEAMAPPS", "/mnt/d/Program Files (x86)/Steam/steamapps")
SAVE = os.environ.get("TML_SAVE") or max(
    (folder for documents in ("Documents", "OneDrive/Documents") for folder in glob.glob(f"/mnt/c/Users/*/{documents}/My Games/Terraria/tModLoader")),
    key=os.path.getmtime, default="")  # The folder that was used last.
WORK = os.environ.get("HOT_WORK", "/tmp/terraria-hot")
TASKLIST = "/mnt/c/Windows/System32/tasklist.exe"
CMD = "/mnt/c/Windows/System32/cmd.exe"
GAME = "steam://rungameid/1281930"  # tModLoader. Steam checks as always whether you own the game.
WAIT = 15  # Seconds.
NEEDS = {"BigWorld": ("PerfKit",), "MonsterKit": ("PathKit", "ActionKit"), "DiggerProbe": ("PathKit", "ActionKit", "MonsterKit"), "PlaceKit": ("PathKit", "ActionKit", "WindowKit"), "FlagProbe": ("PathKit", "ActionKit", "PlaceKit"), "BiomeKit": ("PathKit", "ActionKit"), "BiomeProbe": ("PathKit", "ActionKit", "BiomeKit"), "CrowdKit": ("PathKit",), "CrowdProbe": ("PathKit", "CrowdKit"), "ActionKit": ("PathKit",), "ActionProbe": ("PathKit", "ActionKit"), "MonsterProbe": ("PathKit", "MonsterKit"), "MachineProbe": ("PathKit", "PlaceKit", "WorldKit", "WorldTravel"), "HeightProbe": ("PathKit", "PlaceKit", "WorldKit", "WorldTravel"), "ClassProbe": ("ClassKit",), "Infuser": ("ClassKit", "WindowKit"), "SeatProbe": ("ClassKit", "Infuser"), "PlaceProbe": ("PathKit", "PlaceKit", "WindowKit"), "BaseProbe": ("PathKit", "PlaceKit"), "WorldProbe": ("WorldKit",), "WorkProbe": ("PathKit", "PlaceKit"), "WorldTravel": ("PathKit", "PlaceKit", "WorldKit", "WindowKit"), "VillageProbe": ("PathKit", "PlaceKit", "WorldKit", "WorldTravel")}  # Compiled first.


def prepare():
    os.makedirs(WORK + "/ModSources", exist_ok=True)
    os.makedirs(WORK + "/save/Mods", exist_ok=True)
    game, library = WORK + "/tModLoader", WORK + "/SubworldLibrary.dll"
    if not os.path.exists(game + "/tModLoader.dll"):
        partial = game + ".partial"
        shutil.rmtree(partial, ignore_errors=True)
        shutil.copytree(STEAM + "/common/tModLoader", partial, ignore=shutil.ignore_patterns("dotnet", "Content", "tModLoader-Logs"))
        os.rename(partial, game)
    if not os.path.exists(library):
        versions = [path for path in glob.glob(STEAM + "/workshop/content/1281930/2785100219/20*/SubworldLibrary.tmod")]
        newest = max(versions, key=lambda path: [int(n) for n in path.split("/")[-2].split(".")])
        shutil.copyfile(newest, WORK + "/save/Mods/SubworldLibrary.tmod")
        extract_dll.main(newest, library)
    write_targets()


def write_targets(place=WORK):
    """Tells the projects of the mods where tModLoader is."""
    os.makedirs(place + "/ModSources", exist_ok=True)
    with open(place + "/ModSources/tModLoader.targets", "w") as file:
        file.write(f'<Project><Import Project="{WORK}/tModLoader/tMLMod.targets" /></Project>\n')


def build(name, source, place=WORK):
    """Returns the finished .tmod file. Builds of the same mod at the same time need different places."""
    target, result = f"{place}/ModSources/{name}", f"{place}/save/Mods/{name}.tmod"
    os.makedirs(target, exist_ok=True)
    for entry in os.listdir(target):  # Keeps bin and obj, which makes the next build faster.
        if entry not in ("bin", "obj"):
            path = f"{target}/{entry}"
            shutil.rmtree(path) if os.path.isdir(path) else os.remove(path)
    shutil.copytree(source, target, dirs_exist_ok=True, ignore=shutil.ignore_patterns("bin", "obj"), copy_function=shutil.copyfile)  # A new time: the compiler skips files that look older than what it built.
    if os.path.exists(result):
        os.remove(result)
    dotnet = os.path.expanduser("~/.dotnet")
    environment = dict(os.environ, PATH=dotnet + ":" + os.environ["PATH"], DOTNET_ROOT=dotnet, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", NUGET_PACKAGES=WORK + "/nuget", DOTNET_CLI_HOME=WORK + "/home")
    environment["LD_LIBRARY_PATH"] = WORK + "/tModLoader/Libraries/Native/Linux"  # As its own start script does. Needed to convert pictures.
    needs = [f"-p:{need}Path={WORK}/ModSources/{need}/bin/Debug/net8.0/{need}.dll" for need in NEEDS.get(name, ())]
    # Without Optimize the compiler makes code for a debugger, which the game never speeds up.
    output = subprocess.run(["dotnet", "build", "-v", "q", "-p:Optimize=true", f"-p:ExtraBuildModFlags=-tmlsavedirectory {place}/save", f"-p:SubworldLibraryPath={WORK}/SubworldLibrary.dll", *needs], cwd=target, env=environment, capture_output=True, text=True).stdout
    if not os.path.exists(result):
        raise SystemExit("\n".join(sorted({line for line in output.splitlines() if "error" in line.lower()})) or output)
    return result


def game_is_running():
    return any(line.lower().startswith(("dotnet", "terraria", "tmodloader")) for line in subprocess.run([TASKLIST], capture_output=True, text=True, errors="replace").stdout.splitlines())


def publish(built, folder):
    """Puts the file into the watched folder in one step, and returns the lines with which the running games answer."""
    name, status = os.path.basename(built), folder + "/status.txt"
    os.makedirs(folder, exist_ok=True)
    start = os.path.getsize(status) if os.path.exists(status) else 0
    shutil.copyfile(built, f"{folder}/{name}.new")
    os.replace(f"{folder}/{name}.new", f"{folder}/{name}")
    end = time.time() + WAIT
    while time.time() < end:
        time.sleep(0.3)
        if os.path.exists(status) and os.path.getsize(status) > start:
            time.sleep(1)  # A world server on the same computer answers too.
            with open(status, encoding="utf-8") as file:
                file.seek(start)
                return [line.rstrip("\n").split("\t") for line in file]
    return []


def deliver(name):
    """Compiles the mod and gives it to the game, or installs it when the game is closed."""
    for need in NEEDS.get(name, ()):
        build(need, f"{PROJECT}/mods/{need}")
    built = build(name, f"{PROJECT}/mods/{name}")
    os.makedirs(PROJECT + "/build", exist_ok=True)
    shutil.copyfile(built, f"{PROJECT}/build/{name}.tmod")
    installed = f"{SAVE}/Mods/{name}.tmod"
    if not game_is_running() or not os.path.exists(installed):  # A new file is not in use by the game.
        shutil.copyfile(built, installed)
        print(f"{name}: installed", flush=True)
        return
    answers = publish(built, SAVE + "/HotReload")
    for _, who, _, text in answers:
        print(f"{who}: {text}", flush=True)
    if not answers:
        print(f"{name}: no answer. Is HotReload enabled, and is the game past its loading screen? The file waits in {SAVE}/HotReload.", flush=True)


def enabled():
    path = SAVE + "/Mods/enabled.json"
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8-sig") as file:
        return json.load(file)


def start():
    """The game must be closed. HotReload reads the note and opens the world."""
    if "HotReload" not in enabled():
        mods = enabled() + ["HotReload"]
        with open(SAVE + "/Mods/enabled.json", "w", encoding="utf-8") as file:
            json.dump(mods, file, indent=2)
        print("HotReload: switched on")
    last = [max(glob.glob(f"{SAVE}/{pattern}"), key=os.path.getmtime, default=None) for pattern in ("Players/*.plr", "Worlds/*.wld")]
    if all(last):
        os.makedirs(SAVE + "/HotReload", exist_ok=True)
        with open(SAVE + "/HotReload/return.txt", "w", encoding="utf-8") as file:
            file.write("\n".join(subprocess.check_output(["wslpath", "-w", path], text=True).strip() for path in last))
        print("world: " + os.path.basename(last[1]) + ", player: " + os.path.basename(last[0]))
    subprocess.run([CMD, "/c", "start", "", GAME], cwd="/mnt/c", check=True)
    print("The game is starting.", flush=True)


def newest(name):
    """When a source file of the mod was changed last, and how many there are."""
    files = [os.path.join(folder, file) for folder, _, files in os.walk(f"{PROJECT}/mods/{name}") for file in files if not {"bin", "obj"} & set(folder.split(os.sep))]
    return max(map(os.path.getmtime, files)), len(files)


def watch(names):
    print("Watching " + ", ".join(names) + ". Save a file, and the change goes into the game.", flush=True)
    seen = {name: newest(name) for name in names}
    while True:
        time.sleep(0.5)
        for name in names:
            try:
                now = newest(name)
                if now == seen[name] or time.time() - now[0] < 0.3:  # The editor may still be writing.
                    continue
                seen[name] = now
                deliver(name)
            except SystemExit as error:  # A mistake in the code. The next save tries again.
                print(error, flush=True)
            except OSError as error:  # A file that an editor just replaced.
                print(f"{name}: {error}", flush=True)


def main():
    parser = argparse.ArgumentParser(usage=__doc__)
    parser.add_argument("mods", nargs="*")
    parser.add_argument("--start", action="store_true")
    parser.add_argument("--watch", action="store_true")
    options = parser.parse_args()
    if not os.path.isdir(SAVE + "/Mods"):
        raise SystemExit("The save folder of tModLoader was not found. Set TML_SAVE to the folder that contains Mods.")
    names = options.mods or [name for name in enabled() if os.path.isdir(f"{PROJECT}/mods/{name}")]
    unknown = [name for name in names if not os.path.isdir(f"{PROJECT}/mods/{name}")]
    if unknown:
        raise SystemExit("not a mod of this project: " + ", ".join(unknown))
    begin = options.start and not game_is_running()
    if options.start and not begin:
        print("The game is already running, so it is not started again.")
    prepare()
    for name in dict.fromkeys((["HotReload"] if begin else []) + names):
        deliver(name)
    if begin:
        start()
    if options.watch:
        watch(names)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
