#!/usr/bin/env python3
"""unchecked.py CPP: which functions of ours in the C++ of il2cpp reach into an array without a check of its bounds? CPP: the folder that il2cpp wrote. bench/common.sh calls it for a build with CHECKS=off.

Ours are the files of PocketWasm.dll, of the package's other DLLs and of the program. The class libraries of .NET are built without checks in such a build, and look at what they get themselves.
Known: N.In of Compiled.cs, Memory.In and Cell.At, whose comments say why, and List.Add of .NET, which il2cpp writes into our files and which compares its size with its array before. Ends with 1 when there is another one, or when it finds no function at all.
"""
from pathlib import Path
import re
import sys

KNOWN = {"N_In", "Memory_In", "Cell_At", "List_1_Add"}
FUNCTION = re.compile(r"^[^\n;{}#]*?\b(\w+)_m[0-9A-F]{40}(?:_\w+)? \([^\n;]*\)[^\n;]*\n\{\n(.*?)^\}", re.M | re.S)
seen, bad = 0, set()
for f in sorted(Path(sys.argv[1]).glob("*.cpp")):
    if not re.match(r"(PocketWasm|app|Assembly-CSharp)", f.name):
        continue
    for name, body in FUNCTION.findall(f.read_text(encoding="utf-8", errors="replace")):
        seen += 1
        if re.search(r"(?:At|AddressAt)Unchecked\(", body) and name not in KNOWN:
            bad.add(name)
for name in sorted(bad):
    print("no check of an array in " + name)
if not seen:
    print("no function found in " + sys.argv[1])
print("%d functions, %d without a check of an array" % (seen, len(bad)))
sys.exit(1 if bad or not seen else 0)
