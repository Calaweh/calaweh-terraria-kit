"""Builds a mod and hands it to the running game through the HotReload mod. When the game is closed, the mod is installed in the usual way.

usage: hot.py MOD [MOD ...]      for example: hot.py MonsterKit
Needs the .NET 8 SDK in ~/.dotnet, and tModLoader and Subworld Library from Steam or from download.py. The first build after a restart of the computer takes longer, because tModLoader is copied to memory.
"""
import glob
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
WAIT = 15  # Seconds.
NEEDS = {"BigWorld": "PerfKit", "MonsterProbe": "MonsterKit", "MachineProbe": "WorldTravel", "HeightProbe": "WorldTravel", "ClassProbe": "ClassKit"}  # Compiled first.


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
    shutil.copytree(source, target, dirs_exist_ok=True, ignore=shutil.ignore_patterns("bin", "obj"))
    if os.path.exists(result):
        os.remove(result)
    dotnet = os.path.expanduser("~/.dotnet")
    environment = dict(os.environ, PATH=dotnet + ":" + os.environ["PATH"], DOTNET_ROOT=dotnet, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", NUGET_PACKAGES=WORK + "/nuget", DOTNET_CLI_HOME=WORK + "/home")
    environment["LD_LIBRARY_PATH"] = WORK + "/tModLoader/Libraries/Native/Linux"  # As its own start script does. Needed to convert pictures.
    needs = [f"-p:{NEEDS[name]}Path={WORK}/ModSources/{NEEDS[name]}/bin/Debug/net8.0/{NEEDS[name]}.dll"] if name in NEEDS else []
    output = subprocess.run(["dotnet", "build", "-v", "q", f"-p:ExtraBuildModFlags=-tmlsavedirectory {place}/save", f"-p:SubworldLibraryPath={WORK}/SubworldLibrary.dll", *needs], cwd=target, env=environment, capture_output=True, text=True).stdout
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


def main(names):
    if not os.path.isdir(SAVE + "/Mods"):
        raise SystemExit("The save folder of tModLoader was not found. Set TML_SAVE to the folder that contains Mods.")
    prepare()
    for name in names:
        if name in NEEDS:
            build(NEEDS[name], f"{PROJECT}/mods/{NEEDS[name]}")
        built = build(name, f"{PROJECT}/mods/{name}")
        os.makedirs(PROJECT + "/build", exist_ok=True)
        shutil.copyfile(built, f"{PROJECT}/build/{name}.tmod")
        installed = f"{SAVE}/Mods/{name}.tmod"
        if not game_is_running() or not os.path.exists(installed):  # A new file is not in use by the game.
            shutil.copyfile(built, installed)
            print(f"{name}: installed")
            continue
        answers = publish(built, SAVE + "/HotReload")
        for _, who, _, text in answers:
            print(f"{who}: {text}")
        if not answers:
            print(f"{name}: no answer. Is HotReload enabled, and is the game past its loading screen? The file waits in {SAVE}/HotReload.")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    main(sys.argv[1:])
