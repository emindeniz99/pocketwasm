#!/usr/bin/env python3
"""clears.py FOLDER: from the cells that ../2026-12-27-fewer-cells/record.sh wrote into FOLDER, for 100 cells: calls, registers that a call clears, how many of these are room for constants that the function does not have, and constants that it copies."""
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent / "2026-12-27-fewer-cells"))
from cells import read

KEPT = 8  # Compiler.MostKept
print("| | calls | cleared | room without a constant | constants |\n|---|---:|---:|---:|---:|")
for group, programs in read(sys.argv[1]).items():
    mean = [0.0] * 4
    for functions in programs.values():
        cells = sum(c.hits for f in functions for c in f.cells.values())
        sums = [0] * 4
        for f in functions:
            calls = f.cells[f.order[0]].hits
            sums[0] += calls
            sums[1] += calls * (f.locals - f.given)
            if f.constants:
                sums[2] += calls * (KEPT - f.constants)
                sums[3] += calls * f.constants
        mean = [m + 100 * s / cells / len(programs) for m, s in zip(mean, sums)]
    print(f"| {group} | " + " | ".join(f"{m:.1f}" for m in mean) + " |")
