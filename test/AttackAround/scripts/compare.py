#!/usr/bin/env python3
"""compare.py COMP.dll FOLDER [--invoke NAME]: runs go() of each component in FOLDER here and in wasmtime (WASMTIME), and prints where the two end differently. The words of a trap may differ, its being there not."""
import collections, os, re, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
W = os.environ.get("WASMTIME", "wasmtime")
FLAGS = os.environ.get("FLAGS", "component-model-async=y,component-model-error-context=y,component-model-map=y,component-model-fixed-length-lists=y,component-model-memory64=y")
dll, folder = sys.argv[1:3]
files = sorted(f for f in os.listdir(folder) if f.endswith(".wasm"))
p = subprocess.run(["dotnet", dll, "values", folder], capture_output=True, text=True)
if p.returncode: print("WRONG: it ended with", p.returncode, p.stdout[-300:], p.stderr[-1500:]); sys.exit(1)
ours = dict(l.split("\t", 1) for l in p.stdout.split("\n") if "\t" in l)
def its(f):
    try: p = subprocess.run([W, "run", "-W", FLAGS, "--invoke", "go()", os.path.join(folder, f)], capture_output=True, text=True, timeout=60)
    except subprocess.TimeoutExpired: return "trap: too long"
    if p.returncode == 0: return p.stdout.strip()
    words = [l for l in p.stderr.strip().split("\n") if l.strip()]
    return "trap: " + re.sub(r"^\s*\d+: ", "", words[-1]).replace("wasm trap: ", "")
with ThreadPoolExecutor(4) as pool: theirs = dict(zip(files, pool.map(its, files)))
kinds, same, traps, words = collections.OrderedDict(), 0, 0, collections.Counter()
for f in files:
    a, b = ours.get(f, "nothing"), theirs[f]
    if a == b or a.startswith("trap") and b.startswith("trap"):
        same += 1; traps += a.startswith("trap")
        if a.startswith("trap"): words[re.sub(r"\d+", "N", a)[:80] + "  |  " + re.sub(r"\d+", "N", b)[:80]] += 1
        continue
    n = lambda x: re.sub(r"-?\d+", "N", x)[:120]
    kinds.setdefault("here %s | wasmtime %s" % (n(a), n(b)), []).append((f, a, b))
print("%d components: %d the same, %d of them traps; %d differ" % (len(files), same, traps, len(files) - same))
if "-v" in sys.argv: [print("   ", c, w) for w, c in words.most_common(40)]
for k, all in kinds.items(): print("%d times %s: %s" % (len(all), k, "; ".join("%s %s %s" % x for x in all[:3])[:400]))
sys.exit(1 if kinds else 0)
