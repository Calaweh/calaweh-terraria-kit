#!/usr/bin/env python3
"""Checks docs/TRACEABILITY.md, or shows the history of one requirement.

usage: trace.py            every requirement has code and a test, all files exist, and tests really contain its number
       trace.py L4 [...]   the table row and all commits of a requirement
       trace.py refs FILE  every number in the "Refs:" line of this commit message exists
The rules are written at the top of docs/TRACEABILITY.md.
"""
import glob
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DOCUMENTS = ("REQUIREMENTS.md", "MONSTERS.md", "CLASSES.md", "INFUSER.md", "PLACES.md", "PATHS.md", "WORK.md", "CROWD.md", "ACTIONS.md", "NFR.md", "FOUNDATION.md", "ECOLOGY.md", "CROPS.md", "ROLES.md", "BIOMES.md", "REALMS.md", "LONG_WORLD.md", "DEEP_TOWN.md", "LAW.md", "VANILLA.md", "ENCOUNTERS.md")
NUMBER = r"[A-Z]+[0-9]+"
CANCELLED, OPEN = "取消", "未做"
MEASURED = "没有自动界限", "合并"  # Tests that measure without a limit of their own do not name the requirement.


def read(path):
    with open(os.path.join(ROOT, path), encoding="utf-8") as file:
        return file.read()


def git(*arguments):
    return subprocess.run(["git", "-C", ROOT, *arguments], capture_output=True, text=True).stdout


def requirements(document):
    text = read("docs/requirements/" + document)
    # The tables that define requirements start with the number alone; F13 has a chapter of its own.
    return re.findall(rf"^\| ({NUMBER}) \|", text, re.M) + re.findall(rf"^##.*，({NUMBER})）", text, re.M)


def without_source(document):
    """Requirements in tables with a column for their source, where it is empty."""
    column = None
    for line in read("docs/requirements/" + document).splitlines():
        cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
        if not line.startswith("|"):
            column = None
        elif cells[0] == "编号":
            column = cells.index("来源") if "来源" in cells else None
        elif column is not None and re.fullmatch(NUMBER, cells[0]) and (len(cells) <= column or not cells[column]):
            yield cells[0]


def rows(text=None):
    """(document, number) -> code, test, version, state."""
    result, document = {}, None
    for line in (text or read("docs/TRACEABILITY.md")).splitlines():
        if line.startswith("## "):
            link = re.search(r"\]\((.+?)\)", line)
            document = link and os.path.basename(link[1])
        cells = [cell.strip() for cell in line.strip("|").split(" | ")]
        if document and re.fullmatch(NUMBER, cells[0].strip()):
            key = document, cells[0].strip()
            if key in result:
                raise SystemExit(f"{key} is listed twice")
            result[key] = [cell.strip(" |") for cell in cells[1:]]
    return result


def problems():
    table = rows()
    versions = set(git("tag").split())
    for build in glob.glob(ROOT + "/mods/*/build.txt"):  # The version that is being made has no tag yet.
        with open(build) as file:
            versions.add(f"{os.path.basename(os.path.dirname(build))}-{re.search(r'version = (.+)', file.read())[1].strip()}")
    manual = {int(n) for n in re.findall(r"^\| (\d+) \|", read("docs/MANUAL_TEST.md"), re.M)}
    for path in glob.glob(ROOT + "/docs/requirements/*.md"):
        if os.path.basename(path) not in DOCUMENTS:
            yield f"{os.path.basename(path)} is not checked. Add it to DOCUMENTS in tools/trace.py"
    for document in DOCUMENTS:
        wanted = requirements(document)
        yield from (f"{document}: {n} is defined twice" for n in sorted(set(wanted)) if wanted.count(n) > 1)
        yield from (f"{document}: {n} is missing in TRACEABILITY.md" for n in sorted(set(wanted)) if (document, n) not in table)
        yield from (f"TRACEABILITY.md: {n} does not exist in {document}" for d, n in table if d == document and n not in wanted)
        yield from (f"{document}: {n} does not say who asked for it" for n in without_source(document))
    before = git("show", "HEAD:docs/TRACEABILITY.md")
    yield from (f"{document} {n} has disappeared. Keep the row and write {CANCELLED}" for document, n in (rows(before) if before else {}) if (document, n) not in table)
    runner = read("tests/run.py")
    for (document, number), (code, test, version, state) in table.items():
        where = f"{document} {number}"
        if state.startswith((CANCELLED, OPEN)):
            continue
        files = re.findall(r"`([^`]+)`", code), re.findall(r"`([^`]+)`", test)
        if not files[0]:
            yield f"{where}: no code"
        if not test:
            yield f"{where}: no test"
        yield from (f"{where}: {path} does not exist" for path in files[0] + files[1] if not os.path.exists(os.path.join(ROOT, path)))
        yield from (f"{where}: tests/run.py does not know {path}" for path in files[1] if path.endswith(".py") and path != "tests/run.py" and path not in runner)
        for path in files[1]:
            if path.endswith(("test.py", "gate.py", "Tests.cs")) and os.path.exists(os.path.join(ROOT, path)) and f'"{number}"' not in read(path) and not any(word in test for word in MEASURED):
                yield f"{where}: {path} never checks {number}"
        for first, last in re.findall(r"人工 (\d+)(?:–(\d+))?", test):
            yield from (f"{where}: manual check {n} does not exist" for n in range(int(first), int(last or first) + 1) if n not in manual)
        if version != "—" and version not in versions:
            yield f"{where}: unknown version {version}"


def main(numbers):
    if numbers[:1] == ["refs"]:
        with open(numbers[1], encoding="utf-8") as file:
            named = re.findall(NUMBER, "".join(line for line in file if line.startswith("Refs:")))
        unknown = sorted(set(named) - {number for _, number in rows()})
        print("\n".join(f"Refs: there is no requirement {number}" for number in unknown), end="\n" if unknown else "")
        return bool(unknown)
    for number in numbers:
        for (document, n), cells in rows().items():
            if n == number:
                print(f"{document} {n}: " + " | ".join(cells))
        print(git("log", "--date=short", "--format=  %h %ad %s", "-E", f"--grep=^Refs:.*\\b{number}\\b").rstrip() or "  no commits of its own; see the first commit")
    if numbers:
        return 0
    found = list(problems())
    print("\n".join(found) or f"{len(rows())} requirements can be traced")
    return bool(found)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
