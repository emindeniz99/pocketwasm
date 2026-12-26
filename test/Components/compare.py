#!/usr/bin/env python3
"""compare.py FOLDER: what components damage said of each file there, against what wasm-tools says. Ends with 1 when more differ than those with a known reason."""
from concurrent.futures import ThreadPoolExecutor
import collections
import os
from pathlib import Path
import shutil
import subprocess
import sys

folder = Path(sys.argv[1])
tools = shutil.which("wasm-tools") or str(Path.home() / ".cache/tools/cargo/bin/wasm-tools")
FEATURES = "all,-cm-gc,-cm-values,-cm-nested-names,-shared-everything-threads,-threads,-custom-descriptors,-stack-switching,-wide-arithmetic,-legacy-exceptions,-memory-control"
# Where the two differ for a reason: a part of what wasm-tools says, or of what the check says.
KNOWN = {
    "can only be represented by `i32` here": "a resource whose number has 64 bits, which the standard has as a trial",
}


def one(line):
    name, verdict = line.split("\t", 1)
    r = subprocess.run([tools, "validate", "--features=" + FEATURES, str(folder / (name + ".wasm"))], capture_output=True, text=True)
    return name, verdict, r.returncode == 0, " ".join(r.stderr.split())[:300]


with ThreadPoolExecutor(os.cpu_count()) as pool:
    all_ = list(pool.map(one, (folder / "said.txt").read_text(encoding="utf-8").split("\n")[:-1]))
different, known = [], collections.Counter()
for name, verdict, good, why in all_:
    if (verdict == "1") == good:
        continue
    reason = next((KNOWN[k] for k in KNOWN if k in why or k in verdict), None)
    if reason:
        known[reason] += 1
    else:
        different.append((name, "the check takes it, wasm-tools says: " + why if not good else "wasm-tools takes it, the check says: " + verdict[2:]))
for name, what in different[:60]:
    print(folder / (name + ".wasm"), what)
for reason, n in known.items():
    print(n, "differ:", reason)
print(len(all_), "damaged components,", len(different), "verdicts differ from those of wasm-tools without a known reason")
sys.exit(bool(different))
