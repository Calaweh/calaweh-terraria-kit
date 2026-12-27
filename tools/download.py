#!/usr/bin/env python3
"""Gets tModLoader and Subworld Library from their public GitHub pages, for computers without Steam such as those of GitHub Actions.

usage: download.py [WORK_FOLDER]      default: HOT_WORK, as in hot.py
The versions are fixed here. Nothing of it may be added to this project.
"""
import hashlib
import io
import os
import subprocess
import sys
import urllib.request
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
GAME = "https://github.com/tModLoader/tModLoader/releases/download/v2026.10.3.1/tModLoader.zip"
GAME_HASH = "dea9c28d015997e2f6f4222f29112cf62d456d3be183b088421ef00bf30fd7d4"
LIBRARY = "https://github.com/jjohnsnaill/SubworldLibrary.git"
LIBRARY_COMMIT = "b5a2a395c1b9f42de0adb308f5c33cc34edaf571"  # 2.3.0.1


def main(work):
    os.environ["HOT_WORK"] = work
    import extract_dll
    import hot
    if not os.path.exists(work + "/tModLoader/tModLoader.dll"):
        with urllib.request.urlopen(GAME) as answer:
            data = answer.read()
        if hashlib.sha256(data).hexdigest() != GAME_HASH:
            raise SystemExit("tModLoader.zip is not the expected file")
        with zipfile.ZipFile(io.BytesIO(data)) as file:
            file.extractall(work + "/tModLoader")
    if not os.path.exists(work + "/SubworldLibrary.dll"):
        source = work + "/SubworldLibrary"
        if not os.path.exists(source):
            subprocess.run(["git", "clone", "-q", LIBRARY, source], check=True)
        subprocess.run(["git", "-C", source, "checkout", "-q", LIBRARY_COMMIT], check=True)
        hot.write_targets()
        extract_dll.main(hot.build("SubworldLibrary", source), work + "/SubworldLibrary.dll")


if __name__ == "__main__":
    main(os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else os.environ.get("HOT_WORK", "/tmp/terraria-hot")))
