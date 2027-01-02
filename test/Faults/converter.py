#!/usr/bin/env python3
"""converter.py [random COUNT [SEED]] [-only FILE,FILE] [-name TEXT]: plants faults in copies of the converter for components (plugins/components/join) and of the C# beside it, and looks whether the tests notice them.

Without "random": the faults of faults-converter.txt, all of which have to be noticed; ends with 1 when one gets through.
random COUNT: so many small changes at places chosen by SEED. It prints those that nobody noticed: some change nothing that can be seen, the others show what no test covers.
-only: only faults in these files, such as tasks.c. test/AttackTasks/faults.py has more for the tasks. Needs what test/ComponentConverter/tasks.sh needs.
"""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import random
import re
import shutil
import subprocess
import sys
import tempfile

if sys.argv[1:2] in (["-h"], ["-help"], ["--help"]):
    sys.exit(__doc__)

here = Path(__file__).resolve().parent
project = here.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find, replace  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
cache.mkdir(parents=True, exist_ok=True)
os.environ["PATH"] += ":%s" % (Path.home() / ".cache/tools/cargo/bin")
sdk = Path(os.path.realpath(shutil.which("dotnet"))).parent
csc = sorted(sdk.glob("sdk/*/Roslyn/bincore/csc.dll"))[-1]
references = [x for x in sorted(sdk.glob("packs/Microsoft.NETCore.App.Ref/*/ref/net10.0"))[-1].glob("*.dll")]
JOIN, HOST, test = project / "plugins/components/join", project / "plugins/components/host", project / "test"
FILES = [JOIN / x for x in ("join.c", "runtime.c", "tasks.c", "game.c")] + [HOST / x for x in ("ConvertedComponent.cs", "ComponentConverter.cs")]
CODE = {f.name: f.read_text() for f in FILES}
SETTINGS = '{"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}, "configProperties": {"System.Globalization.Invariant": true, "System.Runtime.TieredPGO": false}}}'
CONVERTER = test / "ComponentConverter"
PROGRAMS = {
    "official": ("NET;WASM_CONVERTED;WASM_PROPOSALS", [test / "Components/Program.cs", test / "Components/Host.cs"]),
    "programs": ("NET;WASM_CONVERTED;WASM_SOCKETS", [CONVERTER / (x + ".cs") for x in ("Program", "Values", "Known", "Programs", "Hurt")]),
    "http": ("NET;WASM_CONVERTED", [*(test / "WasiHttp").glob("*.cs"), test / "Safety/Build.cs"]),
    "attack": ("NET;WASM_COMPONENTS;WASM_NO_ASYNC", [*(test / "AttackJoin").glob("*.cs"), *(project / "src/PocketWasm.Components").glob("*.cs")]),
}


def compiled(out, ticks, sources, *arguments):
    r = subprocess.run(["dotnet", csc, "-nologo", "-optimize+", "-langversion:9.0", "-warn:0", "-define:" + ticks, "-out:%s" % out, *arguments, *["-r:%s" % d for d in references], *sources], capture_output=True, text=True)
    return r.stdout.strip().split("\n")[0] if r.returncode else None


def build(folder, file=None, change=None):
    """The converter or the programs in the folder. None, or what the compiler says."""
    if file is None or file.endswith(".c"):
        for one in [*JOIN.glob("*.c"), JOIN / "build.sh"]:
            shutil.copy(one, folder)
        if file:
            (folder / file).write_text(change)
        r = subprocess.run([folder / "build.sh", folder / "join.wasm"], capture_output=True, text=True, env={**os.environ, "TESTS": str(folder / "work")})
        if r.returncode:
            return r.stderr.strip().split("\n")[0]
    if file is None or file.endswith(".cs"):
        for f in FILES[4:]:
            (folder / f.name).write_text(change if f.name == file else CODE[f.name])
        for name, (ticks, sources) in PROGRAMS.items():
            # The parts for components are no library, so the core is in each program too.
            problem = compiled(folder / (name + ".dll"), ticks, [*sources, *(folder / f.name for f in FILES[4:]), *(project / "src/PocketWasm").glob("*.cs")])
            if problem:
                return problem
            (folder / (name + ".runtimeconfig.json")).write_text(SETTINGS)
    return None


def run(folder, command, slices=""):
    """What it prints, or None when it fails."""
    try:
        r = subprocess.run(["dotnet", folder / (command[0] + ".dll"), *map(str, command[1:])], capture_output=True, text=True, errors="replace", timeout=90, cwd=folder,
                           env={**os.environ, "DOTNET_GCHeapHardLimit": "0x40000000", "CONVERTER": str(folder / "join.wasm"), "SLICES": slices})
        return r.stdout if r.returncode == 0 else None
    except subprocess.TimeoutExpired:
        return None


def tests(folder):
    """What each kind of test says: its name, and whether all is right. The quick ones first."""
    join = folder / "join.wasm"
    counted = ": 1575 passed, .* 0 failed, .* 5 left out, 296 wrong ones taken"
    yield "host", run(folder, ["official", "host", files / "host.wasm"]) is not None
    yield "official", bool(re.search(counted, run(folder, ["official", official]) or ""))
    yield "random", run(folder, ["official", files / "ready"]) is not None
    yield "values", run(folder, ["programs", "values", join, values]) is not None
    yield "attack", told(folder, join) == wanted
    yield "files", run(folder, ["programs", "files", join, files / "wasi2.wasm", folder / "kept", 20, values / "values.wasm", shop]) is not None
    yield "http", all(run(folder, ["http", "run", "fake", http / one, want, *(files / x for x in plugins), *([http / "http3.wasm"] if len(plugins) == 2 else [http / "wasi2http.wasm"])]) is not None for one, want, plugins in (
        ("asks3.wasm", test / "WasiHttp/programs/rust/asks.txt", ("wasi2.wasm", "wasi3.wasm")), ("asks2.wasm", test / "WasiHttp/programs/rust/asks.txt", ())))
    yield "programs", run(folder, ["programs", "programs", join, files / "wasi2.wasm", listed_programs, folder / "files", test / "ComponentPrograms/known.txt", files / "wasi3.wasm", files / "tests.wasm"]) is not None
    yield "hogs", run(folder, ["programs", "hogs", join, files / "hogs.wasm"]) is not None
    yield "hurt", run(folder, ["programs", "hurt", join, official, 1, 300]) is not None
    yield "slices", bool(re.search(counted, run(folder, ["official", official], "7") or ""))


def told(folder, join):
    """What the converted cases of test/AttackJoin give. check.py asks wasmtime whether that is right."""
    return "\n".join(line for command in (["attack", "values", join, cases], *(["attack", "work", join, bombs / b] for b in sorted(os.listdir(bombs)) if b.startswith(("names-that", "types-of-functions", "one-body"))))
                     for line in re.sub(r"\d+ steps.*", "", run(folder, command) or "failed").split("\n"))


def judge(name, file, old, new, place=None):
    """Which tests notice it: a name, "" for none, or None when it does not compile."""
    with tempfile.TemporaryDirectory(prefix="fault.", dir="/dev/shm" if os.access("/dev/shm", os.W_OK) else cache, ignore_cleanup_errors=True) as folder:
        folder = Path(folder)
        for one in made.iterdir():
            os.symlink(one, folder / one.name)
        for one in ("files", "kept", "work"):
            (folder / one).mkdir()
        if file:
            text = CODE[file]
            change = replace(text, old, new, once=False) if place is None else text[:place] + new + text[place + len(old):]
            for one in ([folder / x for x in ("join.wasm", "join.c", "runtime.c", "tasks.c", "game.c", "build.sh")] if file.endswith(".c") else [x for x in folder.iterdir() if x.suffix in (".cs", ".dll", ".json")]):
                if one.is_symlink():
                    one.unlink()
            if build(folder, file, change):
                return None
        for kind, good in tests(folder):
            if not good:
                return kind
    return ""


def listed():
    r = []
    for block in (here / "faults-converter.txt").read_text().split("\n\n"):
        lines = [x for x in block.split("\n") if x and not x.startswith("#")]
        if lines:
            assert len(lines) == 4, block
            r.append((lines[0], lines[1], *(x[2:].replace("\\n", "\n").replace("\\t", "\t") for x in lines[2:])))
    gone = [name for name, file, old, _ in r if not find(CODE[file], old)]
    if gone:
        sys.exit("the code has changed, and these faults have no place any more: " + "; ".join(gone))
    return r


SWAPS = [("<=", "<"), (">=", ">"), (" < ", " <= "), (" > ", " >= "), ("==", "!="), ("!=", "=="), (" + ", " - "), (" - ", " + "), (" & ", " | "), (" | ", " & "), (" && ", " || "), (" || ", " && "), ("<<", ">>"), (">>", "<<"), ("++", "--"), (" * ", " + "), ("true", "false"), ("false", "true"), ("if (", "if (0 && "), ("if (", "if (1 || ")]


def chosen(count, only):
    """Places in the code, and a small change at each."""
    places = []
    for name, text in CODE.items():
        if only and name not in only:
            continue
        for line in re.finditer(r"[^\n]*\n", text):
            code = re.sub(r'"(\\.|[^"\\])*"', lambda m: "_" * len(m[0]), line[0].split("//")[0])
            if code.strip().startswith(("#", "using", "const string", "[")):
                continue
            for old, new in SWAPS:
                if "0 &&" in new or "1 ||" in new:
                    new = new if name.endswith(".c") else new.replace("0", "false").replace("1", "true")
                places += [(name, old, new, line.start() + m.start(), line[0].strip()) for m in re.finditer(re.escape(old), code)]
            # A statement less: a call, or a value that is not kept.
            for m in re.finditer(r"(?<=[;{}\s)])(?!return|break|continue|throw|yield)(?:[\w.]+\([^;{}]*\)|[\w.>\[\]*-]+ [-+|&]?= [^;{}]*);", code):
                if not re.search(r"(\w+ \*?\w+ = |^\s*(var|int|long|u32|static) )", code[max(0, m.start() - 12):m.end()]):
                    places.append((name, line[0][m.start():m.end()], ";", line.start() + m.start(), line[0].strip()))
    return random.sample(places, min(count, len(places)))


arguments = sys.argv[1:]
only = arguments[arguments.index("-only") + 1].split(",") if "-only" in arguments else None
named = arguments[arguments.index("-name") + 1] if "-name" in arguments else ""
printed = lambda *command, **more: subprocess.run([str(x) for x in command], check=True, capture_output=True, text=True, env={**os.environ, **more}).stdout.strip().split("\n")[-1]
files = Path(printed(CONVERTER / "tasks.sh", FILL="1"))
official = printed("python3", test / "Components/prepare.py")
listed_programs = printed("python3", test / "ComponentPrograms/prepare.py")
filled = Path(printed(CONVERTER / "run.sh", FILL="1"))
values, shop = filled / "values", filled / "shop-component.wasm"
http = Path(printed(test / "WasiHttp/run.sh", FILL="1"))
with tempfile.TemporaryDirectory(prefix="made.", dir=cache) as folder:
    folder = Path(folder)
    cases, bombs, made = folder / "cases", folder / "bombs", folder / "made"
    made.mkdir()
    for script, out in (("cases.py", cases), ("bombs.py", bombs)):
        subprocess.run(["python3", test / "AttackJoin" / script, out], check=True, capture_output=True)
    problem = build(made)
    assert problem is None, problem
    shutil.rmtree(made / "work", ignore_errors=True)
    wanted = told(made, made / "join.wasm")
    alone = judge("nothing", "", "", "")
    assert alone == "", "tests fail without a fault: %s" % alone
    if arguments[:1] == ["random"]:
        random.seed(int(arguments[2]) if len(arguments) > 2 and arguments[2].isdigit() else 1)
        faults = [("%s:%d: %s -> %s in: %s" % (f, CODE[f].count("\n", 0, at) + 1, o, n, line[:300]), f, o, n, at) for f, o, n, at, line in chosen(int(arguments[1]), only)]
    else:
        faults = [x for x in listed() if (not only or x[1] in only) and named in x[0]]
    with ThreadPoolExecutor(min(4, os.cpu_count())) as pool:
        def one(x):
            r = judge(*x)
            print("%-14s %s" % ("NOT COMPILED" if r is None else r or "NOT NOTICED", x[0]), file=sys.stderr, flush=True)
            return r
        results = list(pool.map(one, faults))
for x, r in zip(faults, results):
    if r == "" or arguments[:1] != ["random"]:
        print("%-14s %s" % ("NOT COMPILED" if r is None else r or "NOT NOTICED", x[0]))
missed, broken = results.count(""), results.count(None)
print("%d faults: %d noticed, %d not noticed, %d do not compile" % (len(faults), len(faults) - missed - broken, missed, broken))
sys.exit(1 if arguments[:1] != ["random"] and missed + broken else 0)
