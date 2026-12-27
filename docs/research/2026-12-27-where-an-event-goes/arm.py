#!/usr/bin/env python3
"""arm.py FOLDER NAME...: reads what arm.sh counted and says who ran how many instructions, less the run without an event."""
import bisect
import re
import sys
from pathlib import Path

GROUPS = [  # The first that fits.
    ("the main loop", r"^Store_Run_"),
    ("makes register code", r"^(Compiler_|Op_)"),
    ("checks the module", r"^Validator_"),
    ("reads the file", r"^(Reader_|Module_|TypeList_|FuncType_)"),
    ("the collector and new objects", r"^GC_|^_ZN6il2cpp2(vm5Array|vm6Object|gc)|^SZArrayNew|il2cpp_codegen_object_new|WriteBarrier"),
    ("the rest of the core", r"^(Store_|Instance_|Memory_|Function_|Table_|Global_|Extern_|Imports_|KeptCode_|Call_|Limits_|Bits_|Ints_|NameHash_|FunctionCode_|Cell_)"),
    ("the script in C#", r"^(JzScript_|Script_|Utf8_|Work_|Parts_|U3C)"),
]


def read(folder, name, what):
    base, counts = None, {}
    for line in (folder / (name + "." + what)).read_text().split("\n"):
        if line.startswith("map "):
            if base is None and " r" in line:
                base = int(line[4:].split("-")[0], 16)
        elif line:
            a, n = line.split()
            counts[int(a, 16)] = int(n)
    names = []
    for line in (folder / (name + ".names")).read_text().split("\n"):
        part = line.split()
        if len(part) == 3 and part[1] in "tTwW":
            names.append((int(part[0], 16), part[2]))
    places = [a for a, _ in names]
    best = {}
    # A thread of qemu makes the program start at one of these places.
    for d in (0, -0x8200000, 0x8200000):
        r = {}
        for a, n in counts.items():
            i = bisect.bisect_right(places, a - base - d) - 1
            who = names[i][1] if i >= 0 and a - base - d < places[-1] + 4096 else "libc"
            r[who] = r.get(who, 0) + n
        if r.get("libc", 0) < best.get("libc", 1 << 60):
            best = r
    return best


def main():
    folder, names = Path(sys.argv[1]), sys.argv[2:]
    for what, title in (("open", "a new instance"), ("all", "three days with a new instance"), ("first", "the same from the bytes on")):
        columns = []
        for name in names:
            none, r = read(folder, name, "none"), read(folder, name, what)
            groups = {}
            for who in r.keys() | none.keys():
                n = r.get(who, 0) - none.get(who, 0)
                g = next((g for g, p in GROUPS if re.search(p, who)), "copies and clears memory (libc)" if who == "libc" else "the rest")
                groups[g] = groups.get(g, 0) + n
            columns.append(groups)
        print("| ARM64 instructions, thousands: %s | %s |\n|---|%s" % (title, " | ".join(names), "---:|" * len(names)))
        for g in [g for g, _ in GROUPS] + ["copies and clears memory (libc)", "the rest"]:
            print("| %s | %s |" % (g, " | ".join("%.0f" % (c.get(g, 0) / 1000) for c in columns)))
        print("| **together** | %s |\n" % " | ".join("%.0f" % (sum(c.values()) / 1000) for c in columns))


main()
