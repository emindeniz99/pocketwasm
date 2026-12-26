#!/usr/bin/env python3
"""check.py BUILT OUT KNOWN: each case of cases.txt, each bomb and the game of game/, for both converters, against wasmtime (WASMTIME). BUILT is what build.sh prints. KNOWN names the faults that stand: a test that is named there has to fail."""
import os, re, shutil, subprocess, sys
here = os.path.dirname(os.path.abspath(__file__)); built, out, known_file = map(os.path.abspath, sys.argv[1:4]); W = os.environ.get("WASMTIME", "wasmtime"); dll = os.path.join(built, "convert/bin/convert.dll"); large = os.path.join(built, "tool/release/join-component"); small = os.path.join(built, "join.wasm")
known = {l.split(" | ")[0]: 0 for l in open(known_file) if l.strip() and l[0] != "#"}; count = wrong = found = 0
# README.md of tools/join-component: all parts share one memory.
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
cases, joined = os.path.join(out, "cases"), os.path.join(out, "cases-joined"); os.makedirs(joined, exist_ok=True); p = run("python3", os.path.join(here, "cases.py"), cases); print(p.stdout, end="")
ours = {l[0]: l[1:] for l in lines("values", small, cases)}; refused = {}
for f in ours:
    if os.path.exists(os.path.join(joined, f)): os.remove(os.path.join(joined, f))
    p = run(large, os.path.join(cases, f), os.path.join(joined, f)); refused[f] = p.stderr if p.returncode else ""
theirs = {l[0]: l[1] for l in lines("modules", joined)}; end = lambda x: "a trap" if x.startswith("trap") else x
for f, (a, loader) in sorted(ours.items()):
    name = f[:-5].replace("-", " "); p = run(W, "run", "--invoke", "go()", os.path.join(cases, f)); want = p.stdout.strip() if p.returncode == 0 else "trap"
    for tool, got in (("join.wasm", a), ("join-component", "refused" if refused[f] else theirs[f]), ("the loader", loader)): test("%s: %s" % (tool, name), "" if got.startswith("refused") or end(got) == end(want) else "gives %s, and wasmtime %s" % (got, end(want)))
# ---- small files that take long. Three seconds here are far more on a phone.
bombs = os.path.join(out, "bombs"); run("python3", os.path.join(here, "bombs.py"), bombs)
for b in ("instances-that-double-60", "types-that-double-24", "types-of-instances-that-double-60", "names-that-are-looked-for-20000", "types-of-functions-20000", "one-body-written-often-1000", "instances-of-a-large-module-20000", "types-in-types-60000", "lists-in-lists-100000"):
    l = run("dotnet", dll, "time", small, os.path.join(bombs, b + ".wasm")).stdout.strip(); ms = int(re.search(r"converter (\d+) ms", l)[1]); test("join.wasm: " + b.replace("-", " "), l if ms > 3000 else "")
for f in ("resource", "stream"): # of tools/join-component/test/refuse.txt
    text = re.search(r";;; %s: .*?\n(.*?)(?=\n;;; |\Z)" % f, open(os.path.join(here, "../../tools/join-component/test/refuse.txt")).read(), re.S)[1]; path = os.path.join(out, f); open(path + ".wat", "w").write(text)
    run("wasm-tools", "parse", path + ".wat", "-o", path + ".wasm"); p = run("dotnet", dll, "make", small, path + ".joined", path + ".wasm"); test("join.wasm: refuses a %s between the game and the component" % f, "" if p.returncode else "it makes a module")
# ---- the game
g = os.path.join(out, "game"); os.makedirs(os.path.join(g, "bin"), exist_ok=True)
for w in ("same", "asks", "plugin", "program"):
    for c in (["wasm-tools", "component", "embed", os.path.join(here, "game/w.wit"), "--world", w, os.path.join(here, "game", w + ".wat"), "-o", w + ".e"], ["wasm-tools", "component", "new", w + ".e", "-o", w + ".wasm"]):
        p = run(*c, cwd=g)
        if p.returncode: print(w, p.stderr[:300])
for w in ("same", "asks", "program"):
    files = [w + ".wasm"] + (["plugin.wasm"] if w == "program" else []); p = run(large, "-cs", w.capitalize() + ".cs", *files, w + ".large.wasm", cwd=g); p = run("dotnet", dll, "make", small, w + ".small.wasm", *files, cwd=g)
shutil.copy(os.path.join(here, "game/Main.cs.txt"), os.path.join(g, "Main.cs"))
open(os.path.join(g, "game.csproj"), "w").write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Main.cs;Same.cs;Asks.cs;Program.cs" /><Reference Include="%s" /></ItemGroup></Project>' % dll)
p = run("dotnet", "build", "-v", "q", "-nologo", "-o", "bin", cwd=g); q = run("dotnet", "bin/game.dll", g, cwd=g); got = [l.split("\t") for l in q.stdout.split("\n") if "\t" in l]
if len(got) != 6: wrong += 1; print("WRONG the game does not run: " + (p.stdout + q.stderr)[-600:])
for name, bad in got: test(name, bad)
for name in [n for n, x in known.items() if not x]: wrong += 1; print("NOT TRIED " + name)
print("%d tests, %d wrong, %d known faults" % (count, wrong, found)); sys.exit(1 if wrong else 0)
