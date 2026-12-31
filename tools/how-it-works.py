#!/usr/bin/env python3
"""how-it-works.py [check]: counts the lines of the source for the table in docs/how-it-works.md, and looks whether each Class.Member that the page names is still there. check: writes nothing, and fails when the table is old."""
from pathlib import Path
import re
import sys

project = Path(__file__).resolve().parent.parent
source, page = project / "src/PocketWasm", project / "docs/how-it-works.md"
HOUR = 680  # lines that somebody reads in an hour, with care: as much code as 400 lines before the formatter
# What to read together, in this order, and what to look for.
ORDER = [
    ("Limits WasmTrap Operations Externs Imports Checks Frame", "the words that all others use: `Ins`, `Function`, `Call`"),
    ("Reader Module", "nothing is read beyond the end, no list is longer than the file"),
    ("Validator References Objects", "against the standard, rule by rule. Each has a part of the validator, of the compiler and of the types"),
    ("Compiler Cells", "the second table above. Take your time with `last`, `target`, `copies` and `clean`, and with who writes which bits of a cell"),
    ("Interpreter Store Visit Numerics Trace", "`Fuel` with `pc`, `Words` after a call, what `finally` puts back, and that nothing can trap without `Store.At` before it"),
    ("Memory Memories", "sizes near 2^31 and 2^32, values across two pieces"),
    ("Instance", "the order of what is made, and what a failure in the middle leaves"),
    ("Heap Exceptions Lowered LoweredHeap Garbage", "what the collector sees, and when"),
    ("Pause Stacks Switching Atomics Joiner NewCode", "what waits while something else runs or goes"),
    ("Snapshot SavedStart TwoPlaces KeptFile Loader Signature", "files that somebody changed. The curve in `Signature` needs an expert"),
    ("Services ServicesFiles Wasi", "names and sizes that a program chooses. Then plugins/files/files.c, where the file system is"),
    ("Browser Glue Counter", "only with `WASM_BROWSER`. What the browser's engine may do that this core does not, and that each step is counted"),
    ("Simd", "much, and simple: one operation after the other"),
    ("Compiled Profile ../../tools/to-csharp/src/Writer", "only when the game brings compiled modules"),
]


def table():
    rows, all_lines, seen = ["| | Files | Lines | Hours | Look for |", "|---:|---|---:|---:|---|"], 0, set()
    for i, (files, what) in enumerate(ORDER, 1):
        n = sum(len((source / (f + ".cs")).read_text().splitlines()) for f in files.split())
        seen |= set(files.split()); all_lines += n
        rows.append("| %d | %s | %s | %.1f | %s |" % (i, ", ".join("`%s`" % f.split("/")[-1] for f in files.split()), f"{n:,}", n / HOUR, what))
    # LoopTwice: a script makes it from Interpreter, so nobody has to read it.
    missing = {f.stem for f in source.glob("*.cs")} - seen - {"LoopTwice"}
    if missing:
        sys.exit("not in ORDER: " + ", ".join(sorted(missing)))
    rows.append("| | all | %s | %.0f | |" % (f"{all_lines:,}", all_lines / HOUR))
    return "\n".join(rows)


def gone(text):
    """The names Class.Member of the page that no file with this class has."""
    files = [f.read_text() for f in [*source.glob("*.cs"), project / "tools/to-csharp/src/Writer.cs"]]
    for name, member in sorted(set(re.findall(r"`(?:new )?([A-Z]\w+)\.(\w+)", text))):
        if member == "cs":
            continue
        homes = [f for f in files if re.search(r"\b(class|struct) %s\b" % name, f)]
        if homes and not any(re.search(r"\b%s\b *[({;=,]" % member, f) for f in homes):
            yield name + "." + member


old = page.read_text()
new = re.sub(r"(<!-- made by [^\n]*\n).*?(<!-- end -->)", lambda m: m[1] + table() + "\n" + m[2], old, flags=re.S)
lost = list(gone(new))
if lost:
    sys.exit("the page names what is not there: " + ", ".join(lost))
if sys.argv[1:] == ["check"]:
    sys.exit("run tools/how-it-works.py: the table is old" if new != old else 0)
page.write_text(new)
