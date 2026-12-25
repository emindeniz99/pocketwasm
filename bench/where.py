#!/usr/bin/env python3
"""where.py EMPTY PROGRAM [COUNT]: which functions of an il2cpp program are not in the empty one, by size. EMPTY and PROGRAM: folders that size.sh made, below $BENCH/build."""
import collections
import re
import subprocess
import sys


def symbols(folder):
    r = collections.Counter()
    for line in subprocess.run(["llvm-nm", "-S", "--defined-only", folder + "/app"], check=True, capture_output=True, text=True).stdout.splitlines():
        p = line.split()
        if len(p) == 4:
            name = re.sub(r"_[mt]?[0-9A-F]{40}", "", p[3])
            r[("code " if p[2] in "tTwW" else "data ") + name] += int(p[1], 16)
    return r


empty, program = symbols(sys.argv[1]), symbols(sys.argv[2])
more = {k: v - empty[k] for k, v in program.items() if v != empty[k]}
print("code %d, data %d" % tuple(sum(v for k, v in more.items() if k.startswith(kind)) for kind in ("code", "data")))
for name, size in sorted(more.items(), key=lambda x: -x[1])[:int(sys.argv[3]) if len(sys.argv) > 3 else 60]:
    print("%7d %s" % (size, name))
