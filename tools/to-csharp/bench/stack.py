#!/usr/bin/env python3
"""stack.py FOLDER QUICK.cs: compares what clang gives each compiled function on the stack with what to-csharp charges for it. FOLDER: a program that speed.sh built. QUICK.cs: the C# that it was made of.
Compiles the C++ of the module once more with -fstack-usage; x64 only, where a call takes 8 bytes and the registers that a function saves up to 48 more, which clang counts."""
from pathlib import Path
import re
import subprocess
import sys

folder, source = Path(sys.argv[1]), Path(sys.argv[2]).read_text()
charged = {m[1]: int(m[2]) for m in re.finditer(r"\n\t\tpublic static \w+ (f\d+)\([^\n]*\n\t\t\{\n(?:\t\t\t[^\n]*\n)*?\t\t\t\tif \(\(o -= (\d+)\)", source) if m}
every = set(re.findall(r"\n\t\t(?:public static|internal) \w+ ([fdo]\d+)\(", source))
ninja = (folder / "build.ninja").read_text()
name = re.search(r"class (\w+) : Compiled", source)[1]
real, core = {}, {}
for cpp in sorted((folder / "cpp").glob("PocketWasm*.cpp")):
    flags = re.search(r"build \S*%s\.o: cxx \S+\n  flags = (.*)" % re.escape(cpp.name), ninja)[1]
    out = folder / (cpp.name + ".su.o")
    subprocess.run("clang++ -std=c++17 -fno-rtti -c -fstack-usage %s %s -o %s" % (flags, cpp, out), shell=True, check=True)
    for line in out.with_suffix(".su").read_text().splitlines():
        what, size, _ = line.split("\t")
        m = re.search(r"%s(?:_\d+)?_([fdo]\d+)_m[0-9A-F]{40}$" % name, what)
        if m:
            real[m[1]] = int(size) + 8
        else:
            m = re.search(r":((?:Store_(?:Run|Out|Enter|CallHost|Turns|Called|Call|GoOn)|%s_Enter)\w*?)_m[0-9A-F]{40}$" % name, what)
            if m:
                core[m[1]] = int(size) + 8
calls = [(real[f] / charged[f], f, real[f], charged[f]) for f in charged if f in real]
print("%d functions pay: together %d bytes of stack, %d charged" % (len(calls), sum(c[2] for c in calls), sum(c[3] for c in calls)))
print("the worst: " + ", ".join("%s takes %d and pays %d" % c[1:] for c in sorted(calls, reverse=True)[:5]), "; more than it pays: %d" % sum(c[0] > 1 for c in calls))
free = sorted(((real[f], f) for f in every if f in real and f not in charged), reverse=True)
print("those that do not pay, the largest: " + ", ".join("%s %d" % (f, n) for n, f in free[:6]))
print("a change to the interpreter or back: ", core)
