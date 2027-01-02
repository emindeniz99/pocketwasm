#!/usr/bin/env python3
"""tiny.py: builds the core of Tiny with marks (Program.cs), the programs that test it and what they read. RUNS are all of them. For coverage.py and ../Faults/branches.py."""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import shutil
import signal
import subprocess
import sys
import tempfile
import time

here = Path(__file__).resolve().parent
test = here.parent
project = test.parent
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
os.environ["TESTS"] = str(cache)
os.environ["PATH"] += ":%s" % (Path.home() / ".cache/tools/cargo/bin")
TICKS = subprocess.run([sys.executable, project / "unity/parts.py", "tiny"], check=True, capture_output=True, text=True).stdout.strip()
TICKS = os.environ.get("TICKS") or TICKS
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


def build(out, *arguments, ticks=TICKS):
    done("dotnet", csc, "-nologo", "-optimize+", "-debug:portable", "-langversion:9.0", "-warn:0", "-define:" + ticks, "-out:%s" % out, *references, *arguments)


def instrument(dll, to, *folders):
    """A copy that says where it was, and the file for it."""
    say("%s: %s" % (dll.name, done("dotnet", tool / "coverage.dll", dll, to, *folders)))


tool = work / "tool"
done("dotnet", "build", here, "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", tool)
core, twice = work / "core", work / "twice"
plain = work / "plain"


def make(to, ticks):
    """The core with its marks. Twice: with the main loop that phones have, LoopTwice.cs."""
    own = plain / to.name
    own.mkdir(parents=True)
    # Tiny has no signatures, but the tests of the loader want some: "use" brings that file itself.
    (own / "Friends.cs").write_text("".join('[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("%s")]\n' % name for name in ("use", "branches")))
    build(own / "PocketWasm.dll", "-target:library", own / "Friends.cs", *sorted((project / "src/PocketWasm").glob("*.cs")), ticks=ticks)
    instrument(own / "PocketWasm.dll", to, project / "src/PocketWasm")


make(core, TICKS)
make(twice, TICKS + ";WASM_SECOND_SWITCH")

PROGRAMS = {"random": ["Random/Program.cs", "Slices.cs"], "spec": ["Spec/Program.cs", "Slices.cs", "Safety/Build.cs"], "safety": ["Safety/Program.cs", "Safety/Atomics.cs", "Safety/JoinDoor.cs", "Safety/Build.cs"], "stacks": ["Stacks/Program.cs", "Stacks/Official.cs"],
            "branches": ["Branches/Program.cs", "Branches/Shifted.cs", "Safety/Build.cs"], "http": [*("WasiHttp/" + x.name for x in sorted((test / "WasiHttp").glob("*.cs"))), "Safety/Build.cs", "../plugins/components/host/ConvertedComponent.cs", "../plugins/components/host/ComponentConverter.cs"], "use": ["Use/Program.cs", "Safety/Build.cs", "../src/PocketWasm/Signature.cs"], "wasi": [*("Wasi/" + x.name for x in sorted((test / "Wasi").glob("*.cs"))), "Safety/Build.cs", "../plugins/files/RealFolder.cs"], "attack": [*("Attack/" + x.name for x in sorted((test / "Attack").glob("*.cs"))), "Safety/Build.cs", "Wasi/Raw.cs"],
            # With modules of tools/lower.
            "lower": ["Lower/Program.cs", "Safety/Atomics.cs", "Safety/Build.cs"], "switching": ["Stacks/Program.cs", "Stacks/Official.cs"]}


def program(name):
    build(core / (name + ".dll"), "-define:" + {"use": "WASM_SIGNATURES", "http": "WASM_CONVERTED", "lower": "TRANSLATED", "switching": "TRANSLATED"}.get(name, "WASM_NO_WASI"), "-r:%s" % (plain / "core/PocketWasm.dll"), *(test / x for x in PROGRAMS[name]))
    (core / (name + ".runtimeconfig.json")).write_text(
        '{"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}, "configProperties": {"System.Globalization.Invariant": true, "System.Runtime.TieredPGO": false}}}')
    for end in (".dll", ".pdb", ".runtimeconfig.json"):
        shutil.copy(core / (name + end), twice)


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
    for seed, count, parts in ((91001, 40, "operations"), (91002, 1500, ""), (91003, 8000, "damage"), (91004, 1000, "many")):
        file = work / ("%s.modules" % (parts or "all"))
        file.write_bytes(subprocess.run(["node", "--experimental-wasm-exnref", test / "Random/make.js", str(seed), str(count), parts], check=True, capture_output=True).stdout)
        made.append(file)
    return made


def fill(name, *arguments, script="run.sh", **more):
    return done(test / name / script, *arguments, env={**os.environ, "FILL": "1", "TICKS": TICKS, **more}).split()


def translated():
    """Random modules with objects and numbers, each as tools/lower gives it."""
    to = cache / "lower/tool-coverage"
    done("cargo", "build", "-q", "--release", "--locked", "--target-dir", to, "--manifest-path", project / "tools/lower/Cargo.toml")
    for name, script, count, parts in (("objects", "objects.js", 400, "simd exceptions"), ("numbers", "make.js", 400, "simd tail exceptions memories")):
        (work / (name + ".modules")).write_text(done("node", "--experimental-wasm-exnref", test / "Random" / script, "91005", str(count), parts))
        (work / ("lowered-%s.modules" % name)).write_text(done(sys.executable, test / "Lower/modules.py", to / "release/lower", work / (name + ".modules")))


VERSIONS = ("2.0", "3.0", "own", "custom-page-sizes", "lime1")
with ThreadPoolExecutor(os.cpu_count()) as pool:
    jobs = [pool.submit(program, name) for name in PROGRAMS]
    unity, modules = pool.submit(package), pool.submit(random_modules)
    lowered, http = pool.submit(translated), pool.submit(fill, "WasiHttp")
    wasi, use, stacks, branches = pool.submit(fill, "Wasi"), pool.submit(fill, "Use"), pool.submit(fill, "Stacks"), pool.submit(fill, "Branches")
    lower, switching = pool.submit(fill, "Lower", "objects"), pool.submit(fill, "Stacks", script="proposal.sh", LOWER="1")
    official = [pool.submit(done, sys.executable, test / "Spec/prepare.py", v) for v in VERSIONS]
    failed = [job.exception() for job in jobs + official + [unity, modules, lowered, http, wasi, use, stacks, branches, lower, switching] if job.exception()]
    if failed:
        sys.exit("\n".join(map(str, failed)))
    modules, wasi, use, stacks, branches = modules.result(), wasi.result(), use.result(), stacks.result(), branches.result()
    lower, switching = Path(lower.result()[-1]), switching.result()[-1]
say("built")

def http_programs():
    """The program in Rust that asks for all kinds of things, when there is a cargo for it."""
    folder = Path(http.result()[-1])
    return [(folder / one, [folder / (x + ".wasm") for x in plugins]) for one, plugins in (("asks2.wasm", ["wasi2http"]), ("asks3.wasm", ["wasi2", "wasi3", "http3"])) if (folder / one).exists()]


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
    ("branches", "branches", [branches[-1], test / "Branches/cells.txt"], {"DOTNET_GCHeapHardLimit": "0x200000000"}),
    ("branches-memory", "branches", [branches[-1], test / "Branches/cells.txt", "memory"], {"DOTNET_GCHeapHardLimit": "0x20000000"}),
    ("wasi", "wasi", wasi, {}),
    *((how + "random-lowered-" + x, "random", [work / ("lowered-%s.modules" % x), "", "-lowered"], {"TWICE": "1"} if how else {}) for how in ("", "twice-") for x in ("objects", "numbers")),
    ("http-rules", "http", ["rules"], {}),
    *(("http-" + one.stem, "http", ["run", "fake", one, test / "WasiHttp/programs/rust/asks.txt", *plugins], {"CONVERTER": str(project / "plugins/components/made/join.wasm")}) for one, plugins in http_programs()),
    ("lower", "lower", [lower / "objects-lowered.wasm", lower / "values.wasm"], {}),
    ("lower-waits", "lower", ["-", "waits", lower / "waits"], {}),
    ("lower-switching", "switching", ["official", switching, 20], {}),
    *(("attack-" + p, "attack", [p, known], {}) for p in ("hosts", "slow", "memory", "steps", "repairs", "new")),
    *(("twice-spec-" + v, "spec", [cache / ("tests-" + v), "-known", work / "known.txt"], {"TWICE": "1"}) for v in ("2.0", "3.0", "own")),
    *(("twice-random-" + m.stem, "random", [m], {"TWICE": "1"}) for m in modules if m.stem != "damage"),
    ("twice-random-slices", "random", [modules[1]], {"SLICES": "1", "TWICE": "1"}),
    ("twice-stacks", "stacks", [stacks[-1], 20000], {"TWICE": "1"}),
    ("twice-branches", "branches", [branches[-1], test / "Branches/cells.txt"], {"DOTNET_GCHeapHardLimit": "0x200000000", "TWICE": "1"}),
    ("twice-use", "use", [use[-1]], {"TWICE": "1"}),
    ("twice-safety-edges", "safety", ["edges"], {"TWICE": "1"}),
    ("unity-editor", None, [work / "editor"], {}),
    ("unity-player", None, [work / "player"], {}),
]

# These look at the clock, and come one by one.
TIMED = {"safety-attacks", "attack-slow", "attack-steps", "attack-repairs", "attack-new"}


def home(run):
    """The folder of the program, which has the core with its places.txt."""
    name, what, arguments, more = run
    return (twice if "TWICE" in more else core) if what else arguments[0] / "bin"


def go(run, folder, out, limit=900, where=None, files=None, **environment):
    """Runs one with the core in a folder. True when it ends with 0. where: an empty folder to work in. files: one for the disks of WASI."""
    name, what, arguments, more = run
    if what:
        command = ["dotnet", folder / (what + ".dll"), *arguments]
        if what == "wasi":
            command.insert(0, test / "Wasi/small.sh")
            if files:
                command[command.index(wasi[2])] = files
    else:
        command = ["dotnet", folder / "check.dll", work / "package", work / "modules"]
        where = where or arguments[0] / "run"
    with open(out, "w") as to:
        # In a group of its own: what a test started goes with it.
        p = subprocess.Popen([str(x) for x in command], stdout=to, stderr=subprocess.STDOUT, cwd=where, start_new_session=True, env={**os.environ, "DOTNET_GCHeapHardLimit": "0x60000000", "COVERAGE": "1", **more, **environment})
        end = time.monotonic() + limit
        while True:
            try:
                return p.wait(1) == 0
            except subprocess.TimeoutExpired:
                # A test with a fault in the core can say the same for ever.
                if time.monotonic() > end or os.path.getsize(out) > 50_000_000:
                    os.killpg(p.pid, signal.SIGKILL)
                    p.wait()
                    to.write("\nTOO LONG\n")
                    return False


def each(runs, act):
    """Side by side, and those with a clock alone after the others."""
    results = []
    for some, together in (([r for r in runs if r[0] not in TIMED], os.cpu_count()), ([r for r in runs if r[0] in TIMED], 1)):
        with ThreadPoolExecutor(together) as pool:
            results += pool.map(act, some)
    return results


def measure(run):
    """Runs one on the core with marks. Its name, whether it was right, the seconds, and a byte for each place of its core."""
    name, began, covered = run[0], time.time(), work / "covered" / run[0]
    covered.parent.mkdir(exist_ok=True)
    covered.write_bytes(bytes(len((home(run) / "places.txt").read_text().splitlines())))
    good = go(run, home(run), work / (name + ".txt"), COVERED=str(covered))
    say("%-24s %s, %d s" % (name, "ok" if good else "FAILED: %s" % (work / (name + ".txt")), time.time() - began))
    return name, good, time.time() - began, covered.read_bytes()
