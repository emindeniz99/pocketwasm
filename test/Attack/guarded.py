#!/usr/bin/env python3
"""guarded.py [--write]: does guarded.txt have each place where our code gives a length or a place to the array code of .NET? A build for WebGL can leave out the checks of arrays, in .NET's own C++ too, and bench/unchecked.py cannot see that. So a number of a module has to be checked by us before it goes there. This finds no mistake by itself: it stops when a copy is new or changed, and then somebody has to look. Is the number a length of our own array, or does a check stand above it? --write: yes, take the list as it is now."""
from collections import Counter
from pathlib import Path
import re
import sys

root = Path(__file__).resolve().parent.parent.parent
listed = Path(__file__).resolve().parent / "guarded.txt"
copy = re.compile(r"\b(?:Array\.Copy|Buffer\.BlockCopy)\b|\.CopyTo\(")
now = [f"{file.relative_to(root).as_posix()} | {' '.join(line.split())}" for folder in ("src/PocketWasm", "src/PocketWasm.Components", "src/PocketWasm.Guests") for file in sorted((root / folder).glob("*.cs")) for line in file.read_text(encoding="utf-8").splitlines() if copy.search(line)]
if "--write" in sys.argv:
    listed.write_text("# Each copy with the array code of .NET. Somebody looked at every line here: guarded.py says what for.\n" + "\n".join(now) + "\n", encoding="utf-8")
before = Counter(line for line in listed.read_text(encoding="utf-8").splitlines() if not line.startswith("#"))
new, gone = Counter(now) - before, before - Counter(now)
for line in new.elements():
    print("NEW, look at it, then run test/Attack/guarded.py --write:", line)
for line in gone.elements():
    print("gone or changed, run test/Attack/guarded.py --write:", line)
print(f"{len(now)} copies with the array code of .NET, {new.total()} new, {gone.total()} gone")
sys.exit(1 if new or gone else 0)
