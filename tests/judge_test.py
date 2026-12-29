#!/usr/bin/env python3
"""When a missed time counts as "not measured", and when it is a failure (G7). usage: judge_test.py"""
import json
import os
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import run
from perf_gate import check, results


def main():
    slow = ["FAIL  Y11 200 places, longest single step   3.40 ms    limit 2.0", "70 of 71 passed"]
    unit = ["N1  Full_battle_takes_at_most_1_ms_per_update               FAIL (p99 is 2.54 ms)", "134 of 135 passed"]
    lost = ["FAIL  D20 not rebuilt: 1   1.00       limit 0.0", "25 of 26 passed"]
    check("G7", "a missed time is not seen", int(not (run.only_times(slow) and run.only_times(unit))), 0, "")
    check("G7", "something else that fails counts as a time", int(run.only_times(slow + lost) or run.only_times(lost)), 0, "")
    check("G7", "a test that did not reach its end counts as only slow", int(run.only_times(slow[:1] + ["Traceback (most recent call last):"]) or run.only_times(slow[:1] + ["the server does not answer"])), 0, "")
    check("G7", "a test without a count at its end is not seen as slow", int(not run.only_times([slow[0], "PASS  Y8  errors in the server log   0.00   limit 0"])), 0, "")
    check("G7", "an entry with a real failure counts as not measured", int(run.only_unmeasured({"tests": {"a": [False, 1, 1], "b": [False, 1, 1]}, "unmeasured": ["a"]})), 0, "")
    check("G7", "an entry with only times counts as failed", int(not run.only_unmeasured({"tests": {"a": [False, 1, 1], "b": [True, 1, 1]}, "unmeasured": ["a"]})), 0, "")
    with tempfile.TemporaryDirectory() as folder:
        run.REFERENCE = folder + "/reference.json"
        sys.modules["hot"] = type(sys)("hot")
        sys.modules["hot"].game_is_running = lambda: True
        check("G7", "a running game is not noticed", int(run.busy() is None), 0, "")
        sys.modules["hot"].game_is_running = lambda: False
        with open(run.REFERENCE, "w") as file:
            json.dump(0.001, file)  # As if the computer could be far quicker.
        check("G7", "a slow computer is not noticed", int(run.busy() is None), 0, "")
        os.remove(run.REFERENCE)
        check("G7", "the first measure counts as slow", int(run.busy() is not None), 0, "")
    print(f"{sum(results)} of {len(results)} passed")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
