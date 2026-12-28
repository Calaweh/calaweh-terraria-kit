"""Every text exists in English and Chinese with the same numbered places ({0}), every setting has a label, and players never see a text that is written in the code (Y8).

usage: language_test.py
"""
import glob
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LANGUAGES = ("en-US", "zh-Hans")
SHOWN = re.compile(r'(?:NewText|\.Reply|UsageException|FromLiteral)\(\s*(?:Color\.\w+,\s*)?\$?"([^"]*[A-Za-z]{3}[^"]*)"')
SETTING = re.compile(r"^\tpublic (?:int|bool|float|string|[A-Z]\w*) (\w+);", re.M)


def read(path):
    """The texts of a file, by their full key. Enough for our files, not for all of Hjson."""
    texts, groups, many = {}, [], None
    with open(path, encoding="utf-8-sig") as file:
        for line in file.read().splitlines():
            line = line.strip()
            if many is not None:
                if line.endswith("'''"):
                    texts[many[0]] = many[1] + line[:-3]
                    many = None
                else:
                    many[1] += line + "\n"
            elif line == "}":
                groups.pop()
            elif match := re.match(r"([\w.]+):\s*(.*)$", line):
                key = ".".join(groups + [match[1]])
                if match[2] == "{":
                    groups.append(match[1])
                elif len(match[2]) >= 6 and match[2].startswith("'''") and match[2].endswith("'''"):
                    texts[key] = match[2][3:-3]
                elif match[2].startswith("'''"):
                    many = [key, match[2][3:]]
                elif match[2] == "" :
                    many = None
                    texts[key] = ""
                else:
                    texts[key] = match[2].strip('"')
            elif line == "'''":
                many = [key, ""]
    return texts


def main():
    problems = []
    for folder in sorted(glob.glob(ROOT + "/mods/*/")):
        mod = os.path.basename(folder[:-1])
        files = [f"{folder}Localization/{language}_Mods.{mod}.hjson" for language in LANGUAGES]
        texts = [read(path) if os.path.exists(path) else {} for path in files]
        for key in sorted(texts[0].keys() ^ texts[1].keys()):
            problems.append(f"{mod}: {key} is only in one language")
        for key in sorted(texts[0].keys() & texts[1].keys()):
            numbers = [set(re.findall(r"\{\d+", one[key])) for one in texts]
            if numbers[0] != numbers[1]:
                problems.append(f"{mod}: {key} has {numbers[0] or 'nothing'} in English and {numbers[1] or 'nothing'} in Chinese")
        kinds = re.compile(r"class (\w+)(?:\([^)]*\))? : (?:Order|Journey|Commission|Gather)\b")
        for path in glob.glob(folder + "**/*.cs", recursive=True):
            with open(path, encoding="utf-8-sig") as file:
                for line in file:
                    if "abstract" not in line and (match := kinds.search(line)) and f"Orders.{match[1]}.DisplayName" not in texts[0]:
                        problems.append(f"{mod}: the work {match[1]} has no name for players")
        for path in glob.glob(folder + "**/*.cs", recursive=True):
            if "/obj/" in path or "/bin/" in path:
                continue
            with open(path, encoding="utf-8-sig") as file:
                code = file.read()
            for text in SHOWN.findall(code):
                if re.search("[A-Za-z]{3}", re.sub(r"\{[^}]*(\}|$)", "", text)):
                    problems.append(f"{mod}: {os.path.relpath(path, folder)} shows a text that is not in the language files: {text[:60]}")
            for name in re.findall(r"class (\w+) : (?:ModConfig|Settings)", code):
                if "abstract class " + name in code:
                    continue
                for setting in SETTING.findall(code):
                    if f"Configs.{name}.{setting}.Label" not in texts[0]:
                        problems.append(f"{mod}: the setting {name}.{setting} has no label")
    print("\n".join("Y8" + "  " + problem for problem in problems) or "all texts exist in both languages")
    sys.exit(bool(problems))


if __name__ == "__main__":
    main()
