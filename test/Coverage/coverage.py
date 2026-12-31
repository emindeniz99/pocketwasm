#!/usr/bin/env python3
"""coverage.py [-only TEXT]: see ../coverage.sh."""
import collections
import re
import sys

from tiny import RUNS, each, here, home, measure, project, work

only = sys.argv[sys.argv.index("-only") + 1] if "-only" in sys.argv else ""
runs = {r[0]: r for r in RUNS if only in r[0]}
right = True
reached = {}  # a place of any of the four builds: whether
for name, good, _, seen in each(list(runs.values()), measure):
    right &= good
    for number, what in enumerate((home(runs[name]) / "places.txt").read_text().splitlines()):
        # The compiler counts what it makes of a lambda, so a new method gives all behind it another number.
        what = re.sub(r"(>b__|DisplayClass)[\d_]+", r"\1", what)
        reached[what] = reached.get(what, False) or seen[number] == 1
table = collections.defaultdict(lambda: [0] * 4)
missing = []
lines = collections.defaultdict(bool)
# The loop of phones has the switch once more behind the most common cells, for the processor: the same cells, so the first one counts.
again = {n for n, one in enumerate((project / "src/PocketWasm/LoopTwice.cs").read_text().splitlines(), 1) if one.strip() == "switch ((byte)i)"}
again.remove(min(again))
for what, yes in reached.items():
    kind, file, line, column, method, *more = what.split("\t")
    if kind == "case" and file == "LoopTwice.cs" and int(line) in again:
        continue
    if kind == "statement":
        lines[file, int(line)] |= yes
        if not yes:
            missing.append((file, int(line), int(column), kind, method))
    else:
        table[file][2] += yes
        table[file][3] += 1
        if not yes:
            missing.append((file, int(line), int(column), kind, method, *more))
for (file, line), yes in lines.items():
    table[file][0] += yes
    table[file][1] += 1
print("%-22s %15s %7s   %15s %7s" % ("file", "lines", "", "branches", ""))
table["all"] = [sum(row[k] for row in table.values()) for k in range(4)]
for file, (a, b, c, d) in table.items():
    print("%-22s %7d of %4d %6.2f%%   %7d of %4d %6.2f%%" % (file, a, b, 100 * a / b, c, d, 100 * c / max(1, d)))

# Each place that no test takes needs a line in why.txt that says why, and each line there such a place.
sources = [project / "src/PocketWasm", project / "unity/Components"]
text = {file: next(d / file for d in sources if (d / file).exists()).read_text().splitlines() for file in {m[0] for m in missing}}
why = {}
for block in re.split(r"\n\n+", (here / "why.txt").read_text().split("\n\n", 1)[1].strip()):
    head, code, reason = block.split("\n")
    for way in head.split(": ", 1)[1].split(", "):
        why[head.split(": ")[0], way, code.strip()] = reason.strip()
unexplained, used = [], set()
for file, line, column, kind, method, *more in sorted(missing):
    way = " ".join([kind, *more[:2 if kind != "case" else 1]])
    key = "%s %s" % (file, method), way, text[file][line - 1].strip()
    used.add(key)
    if key not in why:
        unexplained.append("%s: %s\n    %s\n    line %d  %s\n" % (*key, line, " ".join(more[2:])))
gone = [k for k in why if k not in used]
(work / "unexplained.txt").write_text("\n".join(unexplained))
print("%d statements and branches that no test takes, %d of them without a reason in why.txt" % (len(missing), len(unexplained)))
if unexplained:
    print("\n" + "\n".join(unexplained))
for k in gone if not only else ():
    print("WRONG a reason in why.txt that is not needed any more: %s: %s\n    %s" % k)
a, b, c, d = table["all"]
print("%s, %d of %d lines and %d of %d branches of Tiny are taken: %s" % ("WRONG: a test failed, or a place has no reason" if unexplained or gone or not right else "right", a, b, c, d, work))
sys.exit(not right or bool(unexplained or gone and not only))
