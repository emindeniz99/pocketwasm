#!/usr/bin/env python3
"""against.py BEFORE AFTER...: how many cells ran, and how many constants a call copied, in what record.sh wrote for each state: in percent of the first one's cells, for each program and as the mean of each group."""
import sys
from pathlib import Path


def count(file):
    cells = copied = 0
    first = 0
    for line in file.read_text().splitlines():
        w = line.split()
        if w[0] == "FUNCTION":
            first = int(w[4]) + 1
        elif w[0] != "GLOBAL":
            if first:
                copied += int(w[0]) * (first - 1)
                first = 0
            cells += int(w[0])
    return cells, copied


before, after = Path(sys.argv[1]), sys.argv[2:]
print("%-22s%12s%8s" % ("", "cells", "copied") + "".join("%18s" % Path(a).name[:16] for a in after))
groups = {}
for f in sorted(before.glob("*.txt")):
    n, k = count(f)
    row = [(100 * k / n, 0)] + [tuple(100 * x / n for x in count(Path(a) / f.name)) for a in after]
    groups.setdefault(f.name.split(".")[0], []).append(row)
    print("%-22s%12d%8.1f" % (f.name[:-4], n, row[0][0]) + "".join("%10.1f%8.1f" % x for x in row[1:]))
for g, rows in groups.items():
    mean = lambda i, j: sum(r[i][j] for r in rows) / len(rows)
    print("%-22s%12s%8.1f" % ("mean of " + g, "", mean(0, 0)) + "".join("%10.1f%8.1f" % (mean(i, 0), mean(i, 1)) for i in range(1, len(after) + 1)))
