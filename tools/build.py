#!/usr/bin/env python3
"""Builds mods into build/, without installing them. usage: build.py MOD [MOD ...]"""
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hot


def main(names):
    if not names:
        raise SystemExit(__doc__)
    hot.prepare()
    os.makedirs(hot.PROJECT + "/build", exist_ok=True)
    for name in names:
        for mod in filter(None, (hot.NEEDS.get(name), name)):
            built = hot.build(mod, f"{hot.PROJECT}/mods/{mod}")
        shutil.copyfile(built, f"{hot.PROJECT}/build/{name}.tmod")
        print(f"build/{name}.tmod")


if __name__ == "__main__":
    main(sys.argv[1:])
