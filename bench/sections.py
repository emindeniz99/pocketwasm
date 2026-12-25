#!/usr/bin/env python3
"""sections.py EMPTY PROGRAM: how much each section of a stripped program grew, as it is and zipped alone. EMPTY and PROGRAM: folders that size.sh made, below $BENCH/build."""
import re
import subprocess
import sys
import zlib


def sections(folder):
    r = {}
    data = open(folder + "/stripped", "rb").read()
    for line in subprocess.run(["llvm-readelf", "-SW", folder + "/stripped"], check=True, capture_output=True, text=True).stdout.split("\n"):
        m = re.match(r"\s*\[\s*\d+\]\s+(\S+)\s+(\S+)\s+\S+\s+(\S+)\s+(\S+)", line)
        if m and m[2] != "NOBITS":
            at, size = int(m[3], 16), int(m[4], 16)
            r[m[1]] = (size, len(zlib.compress(data[at:at + size], 9)))
    return r


a, b = sections(sys.argv[1]), sections(sys.argv[2])
for name in sorted(b, key=lambda n: a.get(n, (0, 0))[1] - b[n][1]):
    size, zipped = (y - x for x, y in zip(a.get(name, (0, 0)), b[name]))
    if size:
        print("%-20s %8d %8d zipped" % (name, size, zipped))
