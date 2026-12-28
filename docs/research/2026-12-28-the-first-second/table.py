#!/usr/bin/env python3
"""table.py first.tsv: the median of the starts for each step, in milliseconds. Steps of the first event come before AGAIN."""
import statistics as st
import sys

modes = {}
for line in open(sys.argv[1], encoding="utf-8"):
    _, mode, *steps = line.rstrip("\n").split("\t")
    part, sums = "", {}
    for step in steps:
        name, value = step.rsplit("=", 1)
        if not value:
            part = name + ": "
            continue
        if name.startswith("FRAME"):
            name = name.split(", number")[0]
        sums[part + name] = sums.get(part + name, 0) + float(value)
    for name, value in sums.items():
        modes.setdefault(mode, {}).setdefault(name, []).append(value)
for mode, steps in modes.items():
    print("==", mode)
    for name, all in steps.items():
        print(f"  {name:55} {st.median(all):7.1f}   {min(all):7.1f} to {max(all):7.1f}  in {len(all)} starts")
