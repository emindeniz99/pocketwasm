#!/usr/bin/env python3
"""compare.py BUILT FOLDER [-w]: runs go() of each component in FOLDER in four ways: with the loader in C#, after plugins/components/join, after tools/join-component, and, with -w or where two differ, in wasmtime (WASMTIME). BUILT is what build.sh prints.
Prints each kind of difference with its shortest names. The words of a trap may differ, its being there not."""
import collections, os, re, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
W = os.environ.get("WASMTIME", "wasmtime"); built, folder = sys.argv[1:3]; dll = os.path.join(built, "convert/bin/convert.dll"); files = sorted(f for f in os.listdir(folder) if f.endswith(".wasm")); joined = os.path.join(folder, "joined"); os.makedirs(joined, exist_ok=True)
def rust(f):
    try: p = subprocess.run([os.path.join(built, "tool/release/join-component"), os.path.join(folder, f), os.path.join(joined, f)], capture_output=True, text=True, timeout=60)
    except subprocess.TimeoutExpired: return "WRONG: too long"
    if p.returncode == 0: return None
    if os.path.exists(os.path.join(joined, f)): os.remove(os.path.join(joined, f))
    return "refused: " + p.stderr.strip()[16:] if p.stderr.startswith("join-component: ") else "WRONG panic: " + p.stderr[:200].replace("\n", " ")
def its(f):
    try: p = subprocess.run([W, "run", "-W", "component-model-async=y,component-model-map=y,component-model-fixed-length-lists=y", "--invoke", "go()", os.path.join(folder, f)], capture_output=True, text=True, timeout=60)
    except subprocess.TimeoutExpired: return "trap: too long"
    if p.returncode == 0: return p.stdout.strip()
    words = [l for l in p.stderr.strip().split("\n") if l.strip()]; return "trap: " + re.sub(r"^\s*\d+: ", "", words[-1]).replace("wasm trap: ", "")
lines = lambda *a: [l.split("\t") for l in subprocess.run(["dotnet", dll, *a], capture_output=True, text=True, errors="replace").stdout.split("\n") if "\t" in l]
with ThreadPoolExecutor(4) as pool: refused = dict(zip(files, pool.map(rust, files)))
ours = {l[0]: l[1:] for l in lines("values", os.path.join(built, "join.wasm"), folder)}; tool = {l[0]: l[1] for l in lines("modules", joined)}
is_trap = lambda x: x.startswith("trap"); x_refused = lambda x: x.startswith("refused"); same = lambda a, b: a == b or is_trap(a) and is_trap(b)
rows = [(f, ours.get(f, ["nothing", "nothing"])[1], ours.get(f, ["nothing"])[0], refused[f] or tool.get(f, "nothing")) for f in files]
ask = [r[0] for r in rows if "-w" in sys.argv or not (same(r[1], r[2]) and same(r[1], r[3]))]
with ThreadPoolExecutor(4) as pool: wasmtime = dict(zip(ask, pool.map(its, ask)))
kinds, equal, traps = collections.OrderedDict(), 0, 0; short = lambda x: "trap" if is_trap(x) else re.sub(r"-?\d+", "N", x)[:60]; no = collections.Counter()
for f, loader, small, large in rows:
    w = wasmtime.get(f, loader)
    if same(loader, small) and same(loader, large) and same(loader, w): equal += 1; traps += is_trap(loader); continue
    # A refusal is an answer: only counted.
    if x_refused(small): no["join.wasm: " + small[9:70]] += 1; small = w
    if x_refused(large): no["join-component: " + re.sub(r"\d+|, (from|to).*", "", large[9:80])] += 1; large = w
    if same(loader, w) and same(small, w) and same(large, w): equal += 1; traps += is_trap(w); continue
    who = [n for n, x in (("loader", loader), ("join.wasm", small), ("join-component", large)) if not same(x, w)]
    kinds.setdefault(("%s differs from wasmtime" % ", ".join(who), short(w), " | ".join(short(x) for x in (loader, small, large))), []).append(f)
print("%d components: %d the same four times, %d of them traps; %d differ" % (len(files), equal, traps, len(files) - equal))
for (who, w, all), names in sorted(kinds.items(), key=lambda x: -len(x[1])): print("%5d  %s: wasmtime %s; loader | join.wasm | join-component: %s; %s" % (len(names), who, w, all, " ".join(sorted(names, key=len)[:3] if "-all" not in sys.argv else names)))
for x, n in no.most_common(12): print("%5d refused by %s" % (n, x))
sys.exit(1 if kinds else 0)
