"""The work of residents on a real server: bags, digging, repairs, houses, orders of players, needs, trade.

A probe (tests/probes/WorkProbe) lets them work faster than the clock and writes down what is wrong.
usage: work_test.py WORK_FOLDER [--world W.wld] [--port 18840]
"""
import argparse
import concurrent.futures
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Bot, Server, wait_for
from perf_gate import check, results

REQUIREMENTS = ("GA4", "D1", "D2", "D3", "D4", "D5", "D6", "D7", "D8", "D9", "D10", "D11", "D12", "D13", "D14", "D15", "D16", "D17", "D18", "D19", "D21", "D22", "EC1", "EC2", "EC3", "EC4", "EC5", "EC8", "EC9", "EC10", "EC11", "EC19", "EC20", "EC21", "EC12", "I10", "I11", "I12", "I13", "I14", "I15", "I16", "I17", "I24", "R12", "R13", "R14", "R15", "R16", "R17", "R18", "R19", "V13", "V14", "LA1", "LA2", "LA3", "LA4", "LA5", "LA6", "LA7", "LA8", "LA9", "LA10", "LA13", "LA14", "LA15", "LA16", "CR1", "CR2", "CR3", "CR4", "CR5", "CR6", "CR7", "CR8", "RO1", "RO2", "RO3", "RO4", "RO5", "RO6", "RO7", "RO8", "RO9", "RO10", "RO11")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--world")
    parser.add_argument("--port", type=int, default=18840)
    parser.add_argument("--only", type=int, nargs="+", help="only these parts, 0 to 11")
    options = parser.parse_args()
    # Several servers at the same time, each with some of the checks.
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        parts = list(pool.map(lambda part: run(options, part), [part for part in (0, 1, 2, 3, 5, 6, 7, 8, 9, 10, 11) if part in (options.only or range(12))]))
    if not options.only or 4 in options.only:
        parts.append(run(options, 4))  # Speed is only right when nothing else runs.
    lines, errors = [line for part in parts for line in part[0]], sum(part[1] for part in parts)
    for line in lines:
        if line.startswith("#"):
            print("      " + line[1:])
            continue
        requirement, what, value, limit, unit = line.split("|")
        check(requirement, what, float(value), float(limit), unit)
    for requirement in REQUIREMENTS if not options.only else ():
        check(requirement, "was not checked", int(not any(line.startswith(requirement + "|") for line in lines)), 0, "")
    check("D4", "errors in the server log", errors, 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


def run(options, part):
    port = options.port + part
    shutil.rmtree(f"{options.work}/gate-{port}", ignore_errors=True)
    path = os.path.abspath(f"{options.work}/work-{port}.txt")
    if os.path.exists(path):
        os.remove(path)
    server = Server(options.work, options.world, port, ["PathKit", "PlaceKit", "WorkProbe"], {}, variables={"WORK_RESULT": path, "WORK_PART": str(part)})
    try:
        bot = Bot(port, "Boss")
        wait_for(lambda: os.path.exists(path) or bot.gone and not server.output(), 110)
        errors = sum(server.output().replace("Exception normal", "").count(word) for word in ("Exception", "Index was", "Object reference"))
    finally:
        server.stop()
    lines = []
    if os.path.exists(path):
        with open(path) as file:
            lines = file.read().splitlines()
    return lines, errors


if __name__ == "__main__":
    sys.exit(main())
