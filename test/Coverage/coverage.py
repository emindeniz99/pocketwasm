#!/usr/bin/env python3
"""coverage.py [-only TEXT] [-keep]: see ../coverage.sh."""
from concurrent.futures import ThreadPoolExecutor
import collections
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time

here = Path(__file__).resolve().parent
test = here.parent
project = test.parent
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))
os.environ["TESTS"] = str(cache)
os.environ["PATH"] += ":%s" % (Path.home() / ".cache/tools/cargo/bin")
TICKS = subprocess.run([sys.executable, project / "unity/parts.py", "tiny"], check=True, capture_output=True, text=True).stdout.strip()
TICKS = os.environ.get("TICKS") or TICKS.replace(";WASM_NO_FILES", "")  # Tiny gets the files of programs
dotnet = Path(os.path.realpath(shutil.which("dotnet"))).parent
csc = sorted(dotnet.glob("sdk/*/Roslyn/bincore/csc.dll"))[-1]
references = ["-r:%s" % d for d in sorted(dotnet.glob("packs/Microsoft.NETCore.App.Ref/*/ref/net10.0"))[-1].glob("*.dll")]
work = Path(tempfile.mkdtemp(prefix="coverage.", dir=cache))
started = time.time()


def say(text):
    print("%4d s  %s" % (time.time() - started, text), file=sys.stderr, flush=True)


class Failed(Exception):
    pass


def done(*command, **more):
    r = subprocess.run([str(x) for x in command], capture_output=True, text=True, **more)
    if r.returncode:
        raise Failed("%s ended with %d:\n%s" % (command[0], r.returncode, (r.stdout + r.stderr)[-3000:]))
    return r.stdout.strip()


def build(out, *arguments):
    done("dotnet", csc, "-nologo", "-optimize+", "-debug:portable", "-langversion:9.0", "-warn:0", "-define:" + TICKS, "-out:%s" % out, *references, *arguments)


def instrument(dll, to, *folders):
    """A copy that says where it was, and the file for it."""
    say("%s: %s" % (dll.name, done("dotnet", tool / "coverage.dll", dll, to, *folders)))
    (to / "covered").write_bytes(bytes(len((to / "places.txt").read_text().splitlines())))


tool = work / "tool"
done("dotnet", "build", here, "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", tool)
core = work / "core"
plain = work / "plain"
plain.mkdir()
# Tiny has no signatures, but the tests of the loader want some: "use" brings that file itself.
(plain / "Friends.cs").write_text('[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("use")]')
build(plain / "WasmCore.dll", "-target:library", plain / "Friends.cs", *sorted((project / "src/WasmCore").glob("*.cs")))
instrument(plain / "WasmCore.dll", core, project / "src/WasmCore")

PROGRAMS = {"random": ["Random/Program.cs", "Slices.cs"], "spec": ["Spec/Program.cs", "Slices.cs", "Safety/Build.cs"], "safety": ["Safety/Program.cs", "Safety/Atomics.cs", "Safety/Build.cs"], "stacks": ["Stacks/Program.cs", "Stacks/Official.cs"],
            "use": ["Use/Program.cs", "Safety/Build.cs", "../src/WasmCore/Signature.cs"], "wasi": [*("Wasi/" + x.name for x in sorted((test / "Wasi").glob("*.cs"))), "Safety/Build.cs", "../plugins/files/RealFolder.cs"], "attack": [*("Attack/" + x.name for x in sorted((test / "Attack").glob("*.cs"))), "Safety/Build.cs", "Wasi/Raw.cs"]}


def program(name):
    build(core / (name + ".dll"), "-define:WASM_SIGNATURES" if name == "use" else "-define:WASM_NO_WASI", "-r:%s" % (plain / "WasmCore.dll"), *(test / x for x in PROGRAMS[name]))
    (core / (name + ".runtimeconfig.json")).write_text(
        '{"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}, "configProperties": {"System.Globalization.Invariant": true, "System.Runtime.TieredPGO": false}}}')


def package():
    """The Unity package on the stand-in for Unity, as in the editor and as in a player, with the core in it."""
    staged = work / "package"
    done(project / "unity/stage.sh", staged, work / "package.zip")
    done(project / "unity/Check/make.sh", work / "modules")
    for editor in ("true", "false"):
        one = work / ("editor" if editor == "true" else "player")
        done("dotnet", "build", project / "unity/Check", "-c", "Release", "-nologo", "-v", "q", "-clp:NoSummary", "-p:Package=%s" % staged, "-p:Editor=" + editor, "-p:Ticks=" + TICKS.replace(";", "%3B"), "-p:BaseIntermediateOutputPath=%s/" % (one / "obj"), "-o", one / "plain")
        shutil.copytree(one / "plain", one / "bin")
        instrument(one / "plain/check.dll", one / "bin", staged / "Runtime", staged / "Components")
        (one / "bin/check.deps.json").unlink()  # it does not name Covered.dll
        (one / "run").mkdir()


def random_modules():
    made = []
    for seed, count, parts in ((91001, 40, "operations"), (91002, 1500, ""), (91003, 8000, "damage")):
        file = work / ("%s.modules" % (parts or "all"))
        file.write_bytes(subprocess.run(["node", "--experimental-wasm-exnref", test / "Random/make.js", str(seed), str(count), parts], check=True, capture_output=True).stdout)
        made.append(file)
    return made


def fill(name):
    return done(test / name / "run.sh", env={**os.environ, "FILL": "1", "TICKS": TICKS}).split()


VERSIONS = ("2.0", "3.0", "own", "custom-page-sizes", "lime1")
with ThreadPoolExecutor(os.cpu_count()) as pool:
    jobs = [pool.submit(program, name) for name in PROGRAMS]
    unity, modules = pool.submit(package), pool.submit(random_modules)
    wasi, use, stacks = pool.submit(fill, "Wasi"), pool.submit(fill, "Use"), pool.submit(fill, "Stacks")
    official = [pool.submit(done, sys.executable, test / "Spec/prepare.py", v) for v in VERSIONS]
    failed = [job.exception() for job in jobs + official + [unity, modules, wasi, use, stacks] if job.exception()]
    if failed:
        sys.exit("\n".join(map(str, failed)))
    modules, wasi, use, stacks = modules.result(), wasi.result(), use.result(), stacks.result()
say("built")

known = test / "Attack/known.txt"
(work / "known.txt").write_text((test / "Spec/known.txt").read_text() + (here / "known.txt").read_text())
RUNS = [
    *(("spec-" + v, "spec", [cache / ("tests-" + v), "-known", work / "known.txt"], {}) for v in VERSIONS),
    ("spec-slices", "spec", [cache / "tests-3.0", "-known", work / "known.txt"], {"SLICES": "1"}),
    *(("random-" + m.stem, "random", [m], {}) for m in modules),
    ("random-slices", "random", [modules[1]], {"SLICES": "1"}),
    ("stacks", "stacks", [stacks[-1], 100000], {}),
    *(("safety-" + p, "safety", [p], {}) for p in ("callbacks", "edges", "attacks")),
    ("safety-damage", "safety", ["damage", 11, 3000, modules[1]], {}),
    ("safety-damage-off", "safety", ["damage", 12, 3000, modules[1], "-off"], {}),
    ("use", "use", [use[-1]], {}),
    ("wasi", "wasi", wasi, {}),
    *(("attack-" + p, "attack", [p, known], {}) for p in ("hosts", "slow", "memory", "steps", "repairs", "new")),
    ("unity-editor", None, [work / "editor"], {}),
    ("unity-player", None, [work / "player"], {}),
]


TIMED = {"safety-attacks", "attack-slow", "attack-steps", "attack-repairs", "attack-new"}


def run(name, what, arguments, more):
    began = time.time()
    if what:
        command = ["dotnet", core / (what + ".dll"), *arguments]
        if what == "wasi":
            command.insert(0, test / "Wasi/small.sh")
        where, covered = None, core / "covered"
    else:
        command, where, covered = ["dotnet", arguments[0] / "bin/check.dll", work / "package", work / "modules"], arguments[0] / "run", arguments[0] / "bin/covered"
    with open(work / (name + ".txt"), "w") as out:
        try:
            code = subprocess.run([str(x) for x in command], stdout=out, stderr=subprocess.STDOUT, cwd=where, timeout=900, env={**os.environ, "COVERED": str(covered), "DOTNET_GCHeapHardLimit": "0x60000000", **more}).returncode
        except subprocess.TimeoutExpired:
            code = "too long"
    say("%-20s %s, %d s" % (name, "ok" if code == 0 else "ENDED WITH %s" % code, time.time() - began))
    return code == 0


only = sys.argv[sys.argv.index("-only") + 1] if "-only" in sys.argv else ""
chosen = [r for r in RUNS if only in r[0]]
right = True
# What counts time comes alone, after the others.
for some, together in (([r for r in chosen if r[0] not in TIMED], os.cpu_count()), ([r for r in chosen if r[0] in TIMED], 1)):
    with ThreadPoolExecutor(together) as pool:
        right = all(list(pool.map(lambda r: run(*r), some))) and right

# Which places were reached, of the core and of the three packages, one by one. A place of the package is the same one in each.
reached = {}  # what: whether
for folder in (core, work / "editor/bin", work / "player/bin"):
    seen = (folder / "covered").read_bytes()
    for number, line in enumerate((folder / "places.txt").read_text().splitlines()):
        reached[line] = reached.get(line, False) or seen[number] == 1
table = collections.defaultdict(lambda: [0] * 4)
missing = []
lines = collections.defaultdict(bool)
for what, yes in reached.items():
    kind, file, line, column, method, *more = what.split("\t")
    if kind == "statement":
        lines[file, int(line)] |= yes
        if not yes:
            missing.append((file, int(line), int(column), kind, method))
    else:
        table[file][2] += yes
        table[file][3] += 1
        if not yes:
            missing.append((file, int(line), int(column), kind, method, *more))
for (file, line), yes in lines.items():
    table[file][0] += yes
    table[file][1] += 1
print("%-22s %15s %7s   %15s %7s" % ("file", "lines", "", "branches", ""))
table["all"] = [sum(row[k] for row in table.values()) for k in range(4)]
for file, (a, b, c, d) in table.items():
    print("%-22s %7d of %4d %6.2f%%   %7d of %4d %6.2f%%" % (file, a, b, 100 * a / b, c, d, 100 * c / max(1, d)))

# Each place that no test takes needs a line in why.txt that says why, and each line there such a place.
sources = [project / "src/WasmCore", project / "unity/Components"]
text = {file: next(d / file for d in sources if (d / file).exists()).read_text().splitlines() for file in {m[0] for m in missing}}
why = {}
for block in re.split(r"\n\n+", (here / "why.txt").read_text().split("\n\n", 1)[1].strip()):
    head, code, reason = block.split("\n")
    for way in head.split(": ", 1)[1].split(", "):
        why[head.split(": ")[0], way, code.strip()] = reason.strip()
unexplained, used = [], set()
for file, line, column, kind, method, *more in sorted(missing):
    way = " ".join([kind, *more[:2 if kind != "case" else 1]])
    key = "%s %s" % (file, method), way, text[file][line - 1].strip()
    used.add(key)
    if key not in why:
        unexplained.append("%s: %s\n    %s\n    line %d  %s\n" % (*key, line, " ".join(more[2:])))
gone = [k for k in why if k not in used]
(work / "unexplained.txt").write_text("\n".join(unexplained))
print("%d statements and branches that no test takes, %d of them without a reason in why.txt" % (len(missing), len(unexplained)))
if unexplained:
    print("\n" + "\n".join(unexplained))
for k in gone if not only else ():
    print("WRONG a reason in why.txt that is not needed any more: %s: %s\n    %s" % k)
print("A TEST FAILED, or a place has no reason: %s" % work if unexplained or gone or not right else "right: %s" % work)
sys.exit(not right or bool(unexplained or gone and not only))
