#!/usr/bin/env python3
"""check.py BUILT OUT KNOWN: each case of cases.txt, each bomb and what is in game/, for the converter and the loader, against wasmtime (WASMTIME). BUILT is what build.sh prints. KNOWN names the faults that stand: a test that is named there has to fail."""
import os, re, subprocess, sys
here = os.path.dirname(os.path.abspath(__file__)); built, out, known_file = map(os.path.abspath, sys.argv[1:4]); W = os.environ.get("WASMTIME", "wasmtime"); dll = os.path.join(built, "convert/bin/convert.dll"); small = os.path.join(built, "join.wasm")
known = {l.split(" | ")[0]: 0 for l in open(known_file) if l.strip() and l[0] != "#"}; count = wrong = found = 0
# README.md of plugins/components/join: all parts share one memory.
DESIGN = ("a place before the memory of a plugin", "a place behind the memory of the program")
def test(name, bad):
    global count, wrong, found
    if name.split(": ")[1] in DESIGN: return print("by design " + name + ": " + bad) if bad else None
    count += 1; is_known = name in known
    if is_known: known[name] = 1
    if bad: wrong += not is_known; found += is_known; print(("known " if is_known else "WRONG ") + name + ": " + bad[:200].replace("\0", "\\0"), flush=True)
    elif is_known: wrong += 1; print("REPAIRED %s: take it out of known.txt" % name)
run = lambda *a, **k: subprocess.run(a, capture_output=True, text=True, errors="replace", **k); lines = lambda *a: [l.split("\t") for l in run("dotnet", dll, *a).stdout.split("\n") if "\t" in l]
# ---- cases
cases = os.path.join(out, "cases"); p = run("python3", os.path.join(here, "cases.py"), cases); print(p.stdout, end=""); end = lambda x: "a trap" if x.startswith("trap") else x
for f, a, loader in sorted(lines("values", small, cases)):
    name = f[:-5].replace("-", " "); p = run(W, "run", "--invoke", "go()", os.path.join(cases, f)); want = p.stdout.strip() if p.returncode == 0 else "trap"
    for tool, got in (("join.wasm", a), ("the loader", loader)): test("%s: %s" % (tool, name), "" if got.startswith("refused") or end(got) == end(want) else "gives %s, and wasmtime %s" % (got, end(want)))
# ---- small files that ask for much work, counted in steps of the engine. Good ones have to become a module, the others may end at the limit.
bombs = os.path.join(out, "bombs"); run("python3", os.path.join(here, "bombs.py"), bombs); GOOD = ("names-that-are-looked-for-20000", "types-of-functions-20000")
for b in GOOD + ("instances-of-a-large-module-20000", "instances-that-double-60", "types-that-double-24", "types-of-instances-that-double-60", "one-body-written-often-1000", "types-in-types-60000", "lists-in-lists-100000"):
    path = os.path.join(bombs, b + ".wasm"); l = run("dotnet", dll, "work", small, path).stdout.strip(); steps = int(re.search(r"(\d+) steps", l)[1]); test("join.wasm: " + b.replace("-", " "), l if steps > 21000000 + 500 * os.path.getsize(path) or b in GOOD and not l.endswith(" bytes") else "")
# ---- what the game gives
g = os.path.join(out, "game"); os.makedirs(g, exist_ok=True)
for w in ("asks", "plugin", "program"):
    for c in (["wasm-tools", "component", "embed", os.path.join(here, "game/w.wit"), "--world", w, os.path.join(here, "game", w + ".wat"), "-o", w + ".e"], ["wasm-tools", "component", "new", w + ".e", "-o", w + ".wasm"]):
        p = run(*c, cwd=g)
        if p.returncode: print(w, p.stderr[:300])
for name, files, a in (("a component that asks for a text and takes none", ["asks.wasm"], []), ("a plugin that asks the game for a text", ["program.wasm", "plugin.wasm"], ["x"])):
    made = os.path.join(g, files[0] + ".joined"); p = run("dotnet", dll, "make", small, made, *files, cwd=g); q = run("dotnet", dll, "game", made, *a); got = (p.stdout + q.stdout).strip(); test("join.wasm: " + name, "" if got == "10804" else "got %s, want 10804" % got)
run("wasm-tools", "parse", os.path.join(here, "game/stream.wat"), "-o", os.path.join(g, "stream.wasm")); made = os.path.join(g, "stream.joined"); run("dotnet", dll, "make", small, made, os.path.join(g, "stream.wasm")); q = run("dotnet", dll, "game", made); got = (q.stdout + q.stderr).strip(); test("join.wasm: a stream of the game with WASM_NO_ASYNC, which is only for the loader", "" if got == "1" else "got " + got[:200])
p = run("node", os.path.join(here, "../../plugins/components/join/join.mjs"), "--known", small, os.path.join(g, "stream.wasm"), made); test("join.wasm: a stream for a game that knows the types ends in a reason", "" if "only a game with ConvertedComponent.cs" in p.stdout + p.stderr else "got " + (p.stdout + p.stderr)[:200])
for name in [n for n, x in known.items() if not x]: wrong += 1; print("NOT TRIED " + name)
print("%d tests, %d wrong, %d known faults" % (count, wrong, found)); sys.exit(1 if wrong else 0)
