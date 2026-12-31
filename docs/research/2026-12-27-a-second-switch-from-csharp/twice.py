#!/usr/bin/env python3
"""twice.py FOLDER FORM [CASE,...]: writes the next step of the main loop again behind the most common cells, in FOLDER/src/PocketWasm/Interpreter.cs. The loop stays written once; this makes the copies from it.

FORM: full: the whole switch behind each of them. few: behind each of them a switch that knows only these cells, and goes to the large one with all others. front: a small loop in front of the large switch, with a body of its own for each of these cells that does not jump.
CASE: as it stands in the source, eight without it. An experiment: tools/checks.py does not know the copies.
"""
import re
import sys
from pathlib import Path

HOT = "Op.AddConst,0x28,0x6A,Op.Copy,0x73,Op.BrIfNot,Op.Const,0x2D"
folder, form = sys.argv[1:3]
hot = (sys.argv[3] if len(sys.argv) > 3 else HOT).split(",")
file = Path(folder) / "src/PocketWasm/Interpreter.cs"
text = file.read_text()
begin = text.index("void Run(Function to, int at)")
end = text.index("            Outside:\n", begin)
run = text[begin:end]
CASE = re.compile(r"^ {20}(?:case ([^:]+)|(default)):$")


def label(name):
    return "L" + re.sub(r"\W+", "_", name)


# The cell is fetched before the switch, so that a copy can go on with it.
old = "                long i = Cell.At(c, pc++);\n"
assert run.count(old) == 1
run = run.replace("            for (; ; )\n            {\n" + old, "            long i;\n            for (; ; )\n            {\n                i = Cell.At(c, pc++);\n")
if form == "few" or form == "front":
    run = run.replace("                switch ((byte)i)\n", "                Large:\n                switch ((byte)i)\n", 1)
assert "i = Cell.At(c, pc++);\n" in run
start = run.index("switch ((byte)i)")
lines, body, large, group, home = run[start:].split("\n"), [], [], [], {}
for line in lines:
    m = CASE.match(line)
    if m:
        group.append(m[1] or m[2])
    elif group:
        # Cases that stand together have one label, behind the last one.
        one = label(group[0])
        if form == "full" or set(group) & set(hot):
            body.append(" " * 24 + one + ":")
        for name in group:
            home[name] = one
            large.append("default: goto %s;" % one if name == "default" else "case %s: goto %s;" % (name, one))
        group = []
    if re.match(r"^\s*#(if|else|endif|elif)", line):
        large.append(line.strip())
    body.append(line)
# Conditions without a case in them are not needed.
while True:
    kept = [x for i, x in enumerate(large) if not (x.startswith("#if") and i + 1 < len(large) and large[i + 1] == "#endif" or x == "#endif" and i and large[i - 1].startswith("#if"))]
    if kept == large:
        break
    large = kept
small = ["case %s: goto %s;" % (x, home[x]) for x in hot] + ["default: goto Large;"]
if form == "front":
    # C# has no jump into a switch from outside of it, so the small loop has bodies of its own, and no cell that jumps.
    front, copies, seen = [], 0, set()
    for name in hot:
        k = next(k for k, x in enumerate(body) if (m := CASE.match(x)) and m[1] == name)
        if name in seen:
            continue
        while CASE.match(body[k - 1]):
            k -= 1
        cases = []
        while m := CASE.match(body[k]):
            cases.append(m[1])
            k += 1
        stop = next(j for j in range(k, len(body)) if body[j] == " " * 24 + "break;")
        part = [x for x in body[k:stop] if x.strip() != home[name] + ":"]
        if any("goto Taken" in x for x in part):
            continue
        seen |= set(cases)
        front += [" " * 20 + "case %s:" % x for x in cases] + part + [" " * 24 + "continue;"]
        copies += 1
    ours = {one + ":" for one in home.values()}
    body = [x for x in body if x.strip() not in ours]
    run = run[:start].replace("                Large:\n", "                switch ((byte)i)\n                {\n" + "\n".join(front) + "\n                }\n") + "\n".join(body)
else:
    step = ["i = Cell.At(c, pc++);", "switch ((byte)i)", "{", *(large if form == "full" else small), "}"]
    copies, k = 0, 0
    while k < len(body):
        if any(body[k] == " " * 24 + home[x] + ":" for x in hot):
            last = next(j for j in range(k + 1, len(body)) if CASE.match(body[j]) or body[j].startswith("#"))
            stop = max(j for j in range(k, last) if body[j] == " " * 24 + "break;")
            body[stop:stop + 1] = [x if x.startswith("#") else " " * 24 + x for x in step]
            copies += 1
        k += 1
    assert copies == len({home[x] for x in hot}), copies
    run = run[:start] + "\n".join(body)
file.write_text(text[:begin] + run + text[end:])
print("%s: %d copies of the next step, %d cases" % (form, copies, sum(x.startswith("case") for x in large)))
