"""Creates a 10000 x 3000 world: how long do the steps take (G1), and does the same seed give the same world (G2)?

Also Y14 of docs/requirements/FOUNDATION.md.
usage: gen_test.py WORK_FOLDER [--port 18100] [--runs 2] [--seed big1]
"""
import argparse
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from harness import Server
from perf_gate import check, results


def create(options, number):
    port = options.port + number
    shutil.rmtree(f"{options.work}/gate-{port}", ignore_errors=True)
    server = Server(options.work, None, port, ["PerfKit", "BigWorld", "GenProbe"], {}, size=3, seed=options.seed)
    server.stop()
    with open(server.probe + ".gen") as file:
        steps = [line.rstrip("\n").split("\t") for line in file]
    shutil.rmtree(server.folder + "/worlds")  # 100 MB in memory.
    return [(int(time), mark, name) for time, mark, name in steps]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("work")
    parser.add_argument("--port", type=int, default=18100)
    parser.add_argument("--runs", type=int, default=2)
    parser.add_argument("--seed", default="big1")
    options = parser.parse_args()
    # One after another: they would slow each other down.
    runs = [create(options, n) for n in range(options.runs)]
    for steps in runs:
        print(f"      {sum(step[0] for step in steps) / 1000:.1f} s; slowest: " + ", ".join(f"{name} {time / 1000:.1f}" for time, _, name in sorted(steps, reverse=True)[:6]))
        print("      fingerprints: " + ", ".join(f"{name} {mark}" for _, mark, name in steps if mark != "-"))
    check("G1", "all steps, fastest run", min(sum(step[0] for step in steps) for steps in runs) / 1000, 60, "s")  # The same as "Y14"
    check("G2", "steps with another result", sum(a[1:] != b[1:] for steps in runs[1:] for a, b in zip(runs[0], steps)), 0, "")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
