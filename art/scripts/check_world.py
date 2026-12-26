"""Checks a stored island: water stays out of the dry caves, and the temple and all chests can be reached.

usage: check_world.py TILES_FILE NAMES_FILE
"""
import sys
from collections import deque

import numpy as np

raw = np.fromfile(sys.argv[1], np.uint8)
width, height, spawn_x, spawn_y = np.frombuffer(raw[:16].tobytes(), np.int32)
tiles = np.frombuffer(raw[16:].tobytes(), np.int16).reshape(height, width, 5)
kind, liquid = tiles[..., 0], tiles[..., 4]
number, solid_types = {}, []
for line in open(sys.argv[2]):
    group, n, solid, name = line.split()
    if group == "T":
        number[name] = int(n)
        if solid == "1" and name != "Bubble":
            solid_types.append(int(n))
solid = np.isin(kind, solid_types)

# A player needs two columns and three rows of free space.
free = np.zeros_like(solid)
free[2:, :-1] = ~(solid[2:, :-1] | solid[1:-1, :-1] | solid[:-2, :-1] | solid[2:, 1:] | solid[1:-1, 1:] | solid[:-2, 1:])
seen = np.zeros_like(solid)
seen[spawn_y - 1, spawn_x] = True
queue = deque([(spawn_y - 1, spawn_x)])
while queue:
    y, x = queue.popleft()
    for a, b in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
        if 0 <= a < height and 0 <= b < width and free[a, b] and not seen[a, b]:
            seen[a, b] = True
            queue.append((a, b))


def reached(name):
    ys, xs = np.nonzero(kind == number[name])
    return sum(seen[y - 1:y + 2, x - 2:x + 2].any() for y, x in zip(ys, xs)), len(ys)


ys, xs = np.nonzero(kind == number["Bubble"])
door_x, door_y = xs.min(), ys.max()
room = np.s_[door_y - 20:door_y + 1, door_x + 5:door_x + 165]
leaks = int((liquid[room] > 0).sum())
moss = int((liquid[250:400, 640:860] > 0).sum())
problems = []
for name in ("Containers", "GiantClam"):
    good, all_ = reached(name)
    print(f"{name}: {good} of {all_} tiles can be reached")
    if good < all_ and name == "Containers" or not good:
        problems.append(name)
print(f"water above the temple pool: {leaks}; water in the moss caves: {moss}")
if leaks or moss:
    problems.append("water")
print("OK" if not problems else "PROBLEM: " + ", ".join(problems))
sys.exit(bool(problems))
