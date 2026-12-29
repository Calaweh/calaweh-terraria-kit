#!/usr/bin/env python3
"""Lists where our mods touch the inside of the game, of tModLoader or of Subworld Library, and compares it with docs/guides/PORTING.md.

usage: inside.py            fails when the code touches something that the document does not name, or no longer touches what it names
       inside.py --write    writes the names into the document; what each file is for must then be added by hand

A new version of the game may change these places without the compiler noticing. Names that are written with nameof are left out: the compiler checks them.
"""
import glob
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DOCUMENT = ROOT + "/docs/guides/PORTING.md"
START, END = "<!-- inside.py -->", "<!-- /inside.py -->"
HEAD = "| 文件 | 改写 | 钩子 | 用名字找的 | 做什么 | 对不上时 |\n|---|---|---|---|---|---|\n"
CHANGES, HOOKS, NAMES = range(3)
PATTERNS = (
    (CHANGES, r"\bIL_(\w+\.\w+)\s*\+="),
    (CHANGES, r"\bMonoModHooks\.Modify\((\w+)"),
    (HOOKS, r"\bOn_(\w+\.\w+)\s*\+="),
    (HOOKS, r"\bMonoModHooks\.Add\((\w+)"),
    (NAMES, r"\.Get(?:Field|Method|Property|NestedType)\(\s*\"(\w+)\""),
    (NAMES, r"\bGetType\(\s*\"([\w.+]+)\""),
    (NAMES, r"\bHidden\.Type\(\s*\"([\w.+]+)\""),
    (NAMES, r"\bHidden\.(?:Get<.+?>|Set|Call)\((?:typeof\([^\"]+?\)|[^\"]+?),\s*\"(\w+)\""),
    (NAMES, r"\(typeof\(\w+\), \"(\w+)\""),
    (NAMES, r"UnsafeAccessor\([^)]*Name = \"(\w+)\""),
)


def touched():
    """File -> three sorted lists: methods that are rewritten, methods with a hook, and members that are found by their name."""
    result = {}
    for path in sorted(glob.glob(ROOT + "/mods/**/*.cs", recursive=True)):
        if "/bin/" in path or "/obj/" in path:
            continue
        with open(path, encoding="utf-8-sig") as file:
            code = re.sub(r"^\s*///.*", "", file.read(), flags=re.M)
        found = [set(), set(), set()]
        for kind, pattern in PATTERNS:
            found[kind].update(re.findall(pattern, code))
        if any(found):
            result[os.path.relpath(path, ROOT)] = [sorted(names) for names in found]
    return result


def rows(text):
    """File -> its cells: three lists of names, what it does, and what happens when something is gone."""
    table = text[text.index(START):text.index(END)]
    result = {}
    for line in table.splitlines():
        cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
        if cells[0].startswith("`"):
            result[cells[0].strip("`")] = [re.findall(r"`([^`]+)`", cell) for cell in cells[1:4]] + cells[4:6]
    return result


def main():
    with open(DOCUMENT, encoding="utf-8") as file:
        text = file.read()
    now, known = touched(), rows(text)
    if sys.argv[1:] == ["--write"]:
        lines = [f"| `{path}` | " + " | ".join(" ".join(f"`{name}`" for name in names) for names in found) + " | " + " | ".join(known.get(path, ["", "", "", "", ""])[3:5]) + " |\n" for path, found in now.items()]
        with open(DOCUMENT, "w", encoding="utf-8") as file:
            file.write(text[:text.index(START)] + START + "\n" + HEAD + "".join(lines) + text[text.index(END):])
        return 0
    problems = []
    for path in sorted(now.keys() | known.keys()):
        for kind, what in ((CHANGES, "rewrites"), (HOOKS, "hooks into"), (NAMES, "looks for")):
            there, written = set(now.get(path, [[]] * 3)[kind]), set(known.get(path, [[]] * 3)[kind])
            problems += [f"{path} {what} {name}, which docs/guides/PORTING.md does not name" for name in sorted(there - written)]
            problems += [f"docs/guides/PORTING.md: {path} no longer {what} {name}" for name in sorted(written - there)]
        if path in now and path in known and not all(known[path][3:5]):
            problems.append(f"docs/guides/PORTING.md does not say what {path} is for, or what happens when something is gone")
    print("\n".join(problems) or f"{len(now)} files touch the inside of the game: {sum(len(found[CHANGES]) for found in now.values())} rewritten, {sum(len(found[HOOKS]) for found in now.values())} hooks, {sum(len(found[NAMES]) for found in now.values())} names")
    if problems:
        print("Avoid it if you can. Otherwise: tools/inside.py --write, then fill in the last two columns.")
    return bool(problems)


if __name__ == "__main__":
    sys.exit(main())
