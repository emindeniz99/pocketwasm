#!/usr/bin/env python3
"""table.py FOLDER...: one table of several runs of bench/speed.sh, which leaves its times in $BENCH/times.*. The first column is "ours".
For each order of the functions the least time of all runs, for other work on the same machine only ever adds time. Then the geometric mean of the orders.
Below the table: the same ratios from every other run alone, to see how sure they are."""

import math
import os
import re
import sys

folders, times, results, rows = sys.argv[1:], {}, {}, []
for run, folder in enumerate(folders):
    for file in sorted(os.listdir(folder)):
        name, order = file.rsplit(".", 1)
        for line in open(os.path.join(folder, file)):
            what, time, result = line.rstrip("\n").split("\t")
            times.setdefault((what, name), {}).setdefault(order, {})[run] = float(time)
            if name == "ours" and what not in rows:
                rows.append(what)
            if results.setdefault(what, result) != result:
                print("DIFFERENT RESULTS:", what, name, result)
names = ["ours"] + sorted({name for _, name in times} - {"ours"})


def mean(x):
    x = list(x)
    return math.exp(sum(map(math.log, x)) / len(x))


def table(runs):
    return {key: mean(min(by[r] for r in runs) for by in orders.values()) for key, orders in times.items()}


def means(t, rows):
    return ["%.3f" % mean(t[w, n] / t[w, "ours"] for w in rows if (w, n) in t) for n in names]


whole, halves = table(range(len(folders))), [table(range(half, len(folders), 2)) for half in (0, 1)]
print("| ms | " + " | ".join(names) + " |\n|---|" + "---:|" * len(names))
for w in rows:
    cells = [(whole[w, n], whole[w, n] / whole[w, "ours"]) if (w, n) in whole else None for n in names]
    print("| " + w + " | " + " | ".join("" if c is None else "%.3g (%.2f)" % c for c in cells) + " |")
for title, some in (("C", "C "), ("QuickJS", "JS "), ("JZ", "JZ "), ("all", "")):
    some = [w for w in rows if re.match(some, w)]
    print(title, len(some), *means(whole, some), "| halves:", *(" ".join(means(half, some)) for half in halves), sep="  ")
for n in names:
    apart = sorted(max(halves[0][w, n] / halves[1][w, n], halves[1][w, n] / halves[0][w, n]) for w in rows if (w, n) in whole)
    print(n, "halves apart: median %.3f, most %.3f" % (apart[len(apart) // 2], apart[-1]))
