#!/usr/bin/env python3
"""twice.py [check]: writes src/PocketWasm/LoopTwice.cs, the main loop for phones, from the one in src/PocketWasm/Interpreter.cs. check: fails when it is not made from today's loop; tools/checks.py asks that too.

On ARM64 clang writes one indirect jump for the whole loop, and the processor guesses badly where it goes. So behind the most common cells, HOT, the made file has the switch once more: a jump for each of them. Nothing else is different.
The loop stays written once, in Interpreter.cs. The two files have the same condition, and one of them is in a build. Which cells are the best: docs/research/2026-12-27-a-second-switch-from-csharp.md.
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LOOP, MADE = ROOT / "src/PocketWasm/Interpreter.cs", ROOT / "src/PocketWasm/LoopTwice.cs"
HOT = ["Op.AddConst", "0x28", "0x6A", "Op.Copy", "0x73", "Op.BrIfNot", "Op.Const", "0x2D"]
FETCH = "i = Cell.At(c, pc++);"
CASE = re.compile(r"^ {20}(?:case ([^:]+)|(default)):(?: *//.*)?$")


def label(name):
    return "L" + re.sub(r"\W+", "_", name)


def twice(text):
    """The text of the made file, from that of Interpreter.cs."""
    begin = text.index("        void Run(Function to, int at)\n")
    when = re.findall(r"^#if (.*WASM_SECOND_SWITCH.*)$", text[:begin], re.M)[-1]
    end = text.index("\n        }\n#endif\n", begin)
    run = text[begin:end]
    # The cell lives outside of the loop, so that a copy of the switch can go on with the next one.
    old = "            for (; ; )\n            {\n                long " + FETCH + "\n"
    assert run.count(old) == 1
    run = run.replace(old, "            long i;\n            for (; ; )\n            {\n                " + FETCH + "\n")
    start = run.index("switch ((byte)i)")
    body, switch, group, home = [], [], [], {}
    for line in run[start:].split("\n"):
        m = CASE.match(line)
        if m:
            group.append(m[1] or m[2])
        elif group:
            # Cases that stand together have one label, behind the last one.
            one = label(group[0])
            body.append(" " * 24 + one + ":")
            for name in group:
                home[name] = one
                switch.append("default: goto %s;" % one if name == "default" else "case %s: goto %s;" % (name, one))
            group = []
        if re.match(r"^\s*#(if|else|endif|elif)", line):
            switch.append(line.strip())
        body.append(line)
    # Conditions without a case in them are not needed.
    while True:
        kept = [x for k, x in enumerate(switch) if not (x.startswith("#if") and switch[k + 1] == "#endif" or x == "#endif" and switch[k - 1].startswith("#if"))]
        if kept == switch:
            break
        switch = kept
    step = [FETCH, "switch ((byte)i)", "{", *("    " + x if x[0] != "#" else x for x in switch), "}"]
    for name in HOT:
        k = body.index(" " * 24 + home[name] + ":")
        last = next(j for j in range(k + 1, len(body)) if CASE.match(body[j]) or body[j].startswith("#"))
        stop = max(j for j in range(k, last) if body[j] == " " * 24 + "break;")
        body[stop:stop + 1] = [x if x[0] == "#" else " " * 24 + x for x in step]
    return """// Made by tools/twice.py from Store.Run in Interpreter.cs: the same loop, with the switch once more behind the %d most common cells. Do not change it here: change Interpreter.cs and run tools/twice.py.
#if %s
using System;

namespace PocketWasm
{
    sealed partial class Store
    {
%s%s
        }
    }
}
#endif
""" % (len(HOT), when, run[:start], "\n".join(body))


def problem():
    """What is wrong with the file, or None."""
    try:
        if not MADE.exists() or MADE.read_text(encoding="utf-8") != twice(LOOP.read_text(encoding="utf-8")):
            return "src/PocketWasm/LoopTwice.cs is not made from today's main loop: run tools/twice.py"
    except (AssertionError, IndexError, KeyError, StopIteration, ValueError) as e:
        return "tools/twice.py does not find its way in Store.Run any more, and phones would keep an old loop: change twice() there (%s %s)" % (type(e).__name__, e)


if __name__ == "__main__":
    if sys.argv[1:] == ["check"]:
        sys.exit(problem())
    if sys.argv[1:]:
        sys.exit(__doc__)
    MADE.write_text(twice(LOOP.read_text(encoding="utf-8")), encoding="utf-8", newline="\n")
    print("src/PocketWasm/LoopTwice.cs: the switch once more behind %d cells" % len(HOT))
