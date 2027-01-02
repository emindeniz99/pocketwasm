#!/usr/bin/env python3
"""plant.py [objects|atomics|switching|twice] [random COUNT [SEED]] [-only PART] [-name TEXT] [-every]: plants faults in copies of the core and looks whether the tests notice them.

objects: with typed references to functions and garbage collection in the build, and the faults of faults-objects.txt. atomics: the same for WASM_ATOMICS and faults-atomics.txt. switching: for WASM_SWITCHING, with the tests of test/Stacks alone.
twice: the main loop that phones have, LoopTwice.cs: the faults of faults.txt that stand in the main loop, in the file that tools/twice.py then makes, and those of faults-twice.txt, which only the made file can have.
-name: only the faults of the list whose name has this text.
-every: which kinds of tests notice each fault. Without it the first one is enough.
Without "random": the faults of faults.txt, all of which the tests together have to notice; ends with 1 when one gets through.
random COUNT: so many small changes at places chosen by SEED: another comparison, sign, number or a statement less. It prints those that nobody noticed: some change nothing that can be seen, the others show
what no test covers.
A fault is noticed when the official tests, with those of test/Spec/own, the random modules (test/Random, made once) or the tests of test/Stacks, test/Safety (without attacks and damage), test/Use, test/Branches, test/Wasi and test/Attack (misbehave; repairs, lines and new when nobody else noticed it) fail or do not end.
-only PART: only faults in that file, such as Compiler, or files for plugins/files/files.c. Needs what those tests need. Uses all cores.
"""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import random
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time

if sys.argv[1:2] in (["-h"], ["-help"], ["--help"]):
    sys.exit(__doc__)

here = Path(__file__).resolve().parent
project = here.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find, replace  # noqa: E402
from twice import twice  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
cache.mkdir(parents=True, exist_ok=True)
# Where cargo put wasm-tools, as in Attack/common.sh.
os.environ["PATH"] += ":%s" % (Path.home() / ".cache/tools/cargo/bin")
dotnet = Path(os.path.realpath(subprocess.run(["which", "dotnet"], check=True, capture_output=True, text=True).stdout.strip())).parent
csc = sorted(dotnet.glob("sdk/*/Roslyn/bincore/csc.dll"))[-1]
references = sorted(dotnet.glob("packs/Microsoft.NETCore.App.Ref/*/ref/net10.0"))[-1]
SWITCHING = "switching" in sys.argv
TWICE = "twice" in sys.argv
OBJECTS, ATOMICS = SWITCHING or "objects" in sys.argv, "atomics" in sys.argv
TICKS = "WASM_SIGNATURES" + (";WASM_SWITCHING" if SWITCHING else ";WASM_PROPOSALS" if OBJECTS else ";WASM_ATOMICS" if ATOMICS else ";WASM_NO_RELAXED_SIMD;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC") + ";WASM_SECOND_SWITCH" * TWICE
CORE = {f.name: f.read_text() for f in sorted((project / "src/PocketWasm").glob("*.cs"))}  # as it is now, whatever changes meanwhile
C = {"files.c": (project / "plugins/files/files.c").read_text()}  # the file system, which only the tests of Wasi and Attack see
SOURCES = {**CORE, **C}


def expectations():
    """What V8 does with the random modules, once for each version of make.js."""
    made = []
    if OBJECTS:
        for i, (parts, count) in enumerate([("where simd exceptions", 900), ("", 700), ("simd exceptions damage", 4000)]):
            file = cache / ("faults-objects-%d-%d-%d.txt" % (i, count, hash_of(project / "test/Random/objects.js")))
            if not file.exists():
                file.write_bytes(subprocess.run(["node", "--experimental-wasm-exnref", project / "test/Random/objects.js", str(78000 + i), str(count), parts], check=True, capture_output=True).stdout)
            made.append(file)
        return made
    if ATOMICS:
        choices = [("where simd atomics operations", 1), ("where simd tail exceptions memories atomics", 2000), ("atomics", 1000)]
    else:
        choices = [("where simd operations", 40), ("", 1200), ("where simd tail exceptions", 1200), ("simd", 1200), ("tail exceptions", 2000), ("simd tail exceptions many", 1200), ("simd tail exceptions damage", 6000)]
    for i, (parts, count) in enumerate(choices):
        file = cache / ("faults-%s%d-%d-%d.txt" % ("atomics-" if ATOMICS else "", i, count, hash_of(project / "test/Random/make.js")))
        if not file.exists():
            text = subprocess.run(["node", "--experimental-wasm-exnref", project / "test/Random/make.js", str(77000 + i), str(count), parts], check=True, capture_output=True).stdout
            file.write_bytes(text)
        made.append(file)
    return made


def hash_of(file):
    import zlib
    return zlib.crc32(file.read_bytes())


def build(out, sources, *arguments):
    """None, or what the compiler says."""
    r = subprocess.run(["dotnet", csc, "-nologo", "-optimize+", "-langversion:9.0", "-warn:0", "-define:" + TICKS, "-out:%s" % out, *arguments, *["-r:%s" % d for d in references.glob("*.dll")], *sources],
                       capture_output=True, text=True)
    return r.stdout.strip().split("\n")[0] if r.returncode else None


def core(folder, file=None, change=None):
    """The core as PocketWasm.dll, with a changed file. None, or what the compiler says."""
    sources = []
    for name, text in CORE.items():
        if TWICE and name == "LoopTwice.cs" and file == "Interpreter.cs":
            try:
                # A fault has a case and its code in one line, and the script wants the form of the formatter.
                formed, had = change, ""
                while formed != had:
                    had, formed = formed, re.sub(r"(?m)^( {20})(case [^:\n]+:) +(?=\S)", r"\1\2\n\1", formed)
                text = twice(formed)
            except (AssertionError, IndexError, KeyError, StopIteration, ValueError) as e:
                return "tools/twice.py does not make a loop of it: %r" % e
        (folder / name).write_text(change if name == file else text)
        sources.append(folder / name)
    # test/Branches looks inside.
    (folder / "Friends.cs").write_text('[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("branches")]')
    return build(folder / "PocketWasm.dll", [*sources, folder / "Friends.cs"], "-target:library")


def programs():
    """The test programs, made once. Only the core beside them changes with a fault."""
    folder = Path(tempfile.mkdtemp(prefix="programs.", dir=cache))
    assert core(folder) is None
    for name, *sources in (("random", "Random/Program.cs", "Slices.cs"), ("spec", "Spec/Program.cs", "Slices.cs", "Safety/Build.cs"), ("branches", "Branches/Program.cs", "Branches/Shifted.cs", "Safety/Build.cs"), ("safety", "Safety/Program.cs", "Safety/Atomics.cs", "Safety/JoinDoor.cs", "Safety/Build.cs"), ("stacks", "Stacks/Program.cs", "Stacks/Official.cs"), ("use", "Use/Program.cs", "Safety/Build.cs"), ("wasi", "Wasi/Program.cs", "Wasi/Real.cs", "../plugins/files/RealFolder.cs", "Wasi/Device.cs", "Wasi/Raw.cs", "Safety/Build.cs"), ("attack", *("Attack/" + x.name for x in sorted((project / "test/Attack").glob("*.cs"))), "Safety/Build.cs", "Wasi/Raw.cs"), ("files", *("AttackFiles/" + x.name for x in sorted((project / "test/AttackFiles").glob("*.cs"))), "Safety/Build.cs", "Wasi/Raw.cs", "../samples/sqlite/Sqlite.cs", "../samples/ready/Emscripten.cs")):
        (folder / (name + ".runtimeconfig.json")).write_text(
            '{"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}, "configProperties": {"System.Globalization.Invariant": true, "System.Runtime.TieredPGO": false}}}')
        problem = build(folder / (name + ".dll"), [project / "test" / x for x in sources], "-define:NET", "-r:%s" % (folder / "PocketWasm.dll"))
        assert problem is None, problem
    return [x for x in folder.iterdir() if x.suffix in (".dll", ".json") and x.name != "PocketWasm.dll"]


# A fault can make a program take all memory of the machine.
LIMITED = {**os.environ, "DOTNET_GCHeapHardLimit": "0x30000000"}


clean = False  # While nothing is planted a test that fails says why.


def run(*command, system=""):
    """True when the test passes. One that prints without an end is stopped: with a fault some do, and their text once took all memory of the machine."""
    names = " ".join(Path(str(x)).name for x in command)
    with tempfile.TemporaryFile() as said:
        p = subprocess.Popen([*([project / "test/Wasi/small.sh"] if command[0].name == "wasi.dll" else []), "dotnet", *map(str, command)], stdout=said, stderr=said, start_new_session=True, env={**LIMITED, **({"DOTNET_GCHeapHardLimit": "0x200000000"} if command[0].name == "branches.dll" else {}), **({"FILES_WASM": str(system)} if system else {})})
        end = time.monotonic() + (600 if command[0].name == "files.dll" else 150)
        while True:
            try:
                p.wait(1)
                break
            except subprocess.TimeoutExpired:
                isLong = os.fstat(said.fileno()).st_size > 50_000_000
                if isLong or time.monotonic() > end:
                    os.killpg(p.pid, signal.SIGKILL)
                    p.wait()
                    # With a fault that never ends this is right. With many of them the machine is too slow, and faults count as noticed that nobody noticed.
                    print("  %s: %s" % ("prints without an end" if isLong else "too long", names), file=sys.stderr, flush=True)
                    return False
        if p.returncode and clean:
            said.seek(max(0, said.seek(0, os.SEEK_END) - 2000))
            print("  " + names + ":\n" + said.read().decode(errors="replace"), file=sys.stderr, flush=True)
        return p.returncode == 0


def judge(*fault):
    """Which tests notice it: a set, or None when it does not compile."""
    # In memory when there is any: the tests of files wait for the disk after each change, and four at a time wait half a minute.
    with tempfile.TemporaryDirectory(prefix="fault.", dir="/dev/shm" if os.access("/dev/shm", os.W_OK) else cache, ignore_cleanup_errors=True) as folder:
        return judged(Path(folder), *fault)


def judged(folder, name, file, old, new, place=None):
    change = None
    if file:
        text = SOURCES[file]
        assert place is None or text[place:place + len(old)] == old
        change = replace(text, old, new, once=False) if place is None else text[:place] + new + text[place + len(old):]
    if core(folder, file, change):
        return None
    system = wasi[3]
    if file in C:
        (folder / file).write_text(change)
        system = folder / "files.wasm"
        for name, flags in (("files.wasm", ""), ("files.cut", "-DCUT -I%s" % (project / "test/Wasi"))):
            if subprocess.run([project / "plugins/files/build.sh", folder / name], capture_output=True, env={**os.environ, "FLAGS": flags + " -Wno-unused -Wno-error", "SOURCE": str(folder / file)}).returncode:
                return None
    for one in made:
        shutil.copy(one, folder)
    noticed = set()
    # The tests of files fill a folder, so each run gets its own.
    shutil.copytree(wasi[2], folder / "files", symlinks=True)
    for kind, commands in (
            ("wasi", [("wasi.dll", wasi[0], wasi[1], folder / "files", system, *wasi[4:])]),
            ("random", [("random.dll", e, "-first", *(["-where"] if e in WITH_CALLS else [])) for e in modules]),
            ("official", [("spec.dll", cache / ("tests-" + v), "-known", project / "test/Spec/known.txt") for v in ("own", "2.0", "3.0", "custom-page-sizes") + (("compact-import-section", "wide-arithmetic") if OBJECTS else ("threads",) if ATOMICS else ())]),
            ("stacks", [("stacks.dll", tasks, 100000)] + [("stacks.dll", "official", switching)] * OBJECTS),
            ("safety", [("safety.dll", part) for part in ("callbacks", "edges")]),
            ("use", [("use.dll", files, "short")]),
            ("branches", [("branches.dll", branches, project / "test/Branches/cells.txt")]),
            ("attack", [("attack.dll", part, project / "test/Attack/known.txt") for part in ("hosts", "slow", "memory")])):
        if file in C and kind != "wasi" or SWITCHING and kind != "stacks":
            continue
        if not all(run(folder / command[0], *command[1:]) for command in commands):
            noticed.add(kind)
            if not every and file:
                break
    # These take longer, and some of them measure time.
    if not noticed and not SWITCHING and not all(run(folder / "attack.dll", *command, project / "test/Attack/known.txt", system=system) for command in ((("new",),) if file in C else (("repairs",), ("lines", texts), ("new",)))):
        noticed.add("attack")
    if not noticed and file in ("files.c", "Services.cs", "ServicesFiles.cs", "Instance.cs"):
        (folder / "attacked").mkdir()
        if not run(folder / "files.dll", system, "tests", folder / "attacked", project / "test/AttackFiles/known.txt", folder):
            noticed.add("files")
    return noticed


def listed():
    r = []
    lists = ["faults.txt", "faults-twice.txt"] if TWICE else ["faults-switching.txt" if SWITCHING else "faults-objects.txt" if OBJECTS else "faults-atomics.txt" if ATOMICS else "faults.txt"]
    for block in "\n\n".join((here / one).read_text() for one in lists).split("\n\n"):
        lines = [x for x in block.split("\n") if x and not x.startswith("#")]
        if lines:
            assert len(lines) == 4, block
            r.append((lines[0], lines[1], *(x[2:].replace("\\n", "\n").replace("\\t", "\t") for x in lines[2:])))
    if TWICE:
        text = SOURCES["Interpreter.cs"]
        run = text[text.index("        void Run(Function to, int at)"):text.index('Trap(f, pc, "out of bounds memory access");')]
        r = [x for x in r if x[1] == "LoopTwice.cs" or x[1] == "Interpreter.cs" and find(run, x[2])]
    gone = [name for name, file, old, _ in r if not find(SOURCES[file], old)]
    if gone:
        sys.exit("the code has changed, and these faults have no place any more: " + "; ".join(gone))
    return r


SWAPS = [("<=", "<"), (">=", ">"), (" < ", " <= "), (" > ", " >= "), ("==", "!="), ("!=", "=="), (" + ", " - "), (" - ", " + "), (" & ", " | "), (" | ", " & "), (" && ", " || "), (" || ", " && "), (" ^ ", " & "),
         ("<<", ">>"), (">>", "<<"), ("++", "--"), (" * ", " + "), ("true", "false"), ("false", "true"), ("(int)", "(sbyte)"), ("(uint)", "(int)"), ("(ulong)", "(long)"), ("(short)", "(ushort)"), ("(byte)", "(sbyte)")]


def chosen(count, only):
    """Places in the code, not in comments, and a small change at each."""
    places = []
    for name, text in SOURCES.items():
        if only and Path(name).stem != only:
            continue
        for line in re.finditer(r"[^\n]*\n", text):
            code = line[0]
            if code.strip().startswith(("//", "#", "using", "const string")) or "///" in code:
                continue
            code = code.split("//")[0]
            for old, new in SWAPS:
                for m in re.finditer(re.escape(old), code):
                    places.append((name, old, new, line.start() + m.start(), line[0].strip()))
            for m in re.finditer(r"(?<![\w.\"])\d+(?![\w.\"])", code):
                places.append((name, m[0], str(int(m[0]) + 1), line.start() + m.start(), line[0].strip()))
            if re.fullmatch(r"\s*[^{}]*;\s*", code) and not re.match(r"\s*(int|long|return|break|goto|var|bool|public|internal|readonly|private)\b", code):
                places.append((name, code.strip(), ";", line.start() + len(code) - len(code.lstrip()), line[0].strip()))
    return random.sample(places, min(count, len(places)))


arguments = [a for a in sys.argv[1:] if a not in ("objects", "atomics", "switching", "twice")]
only = arguments[arguments.index("-only") + 1] if "-only" in arguments else None
named = arguments[arguments.index("-name") + 1] if "-name" in arguments else ""
modules = expectations()
WITH_CALLS = {e for e in modules if "@" in e.read_text()}
made = programs()
texts = Path(tempfile.mkdtemp(prefix="texts.", dir=cache))
for f in (project / "test/Attack/programs/objects").glob("*.wat"):
    subprocess.run(["wasm-tools", "parse", f, "-o", texts / (f.stem + ".wasm")], check=True)
every = "-every" in arguments  # else one kind of test that notices is enough
wasi = subprocess.run([project / "test/Wasi/run.sh"], check=True, capture_output=True, text=True, env={**os.environ, "FILL": "1"}).stdout.split()
tasks = subprocess.run([project / "test/Stacks/run.sh"], check=True, capture_output=True, text=True, env={**os.environ, "FILL": "1", "TICKS": TICKS}).stdout.strip()
switching = OBJECTS and subprocess.run([project / "test/Stacks/proposal.sh"], check=True, capture_output=True, text=True, env={**os.environ, "FILL": "1", "TICKS": TICKS}).stdout.strip()
branches = subprocess.run([project / "test/Branches/run.sh"], check=True, capture_output=True, text=True, env={**os.environ, "FILL": "1"}).stdout.strip()
files = subprocess.run([project / "test/Use/run.sh"], check=True, capture_output=True, text=True, env={**os.environ, "FILL": "1"}).stdout.strip()
if arguments[:1] == ["random"]:
    random.seed(int(arguments[2]) if len(arguments) > 2 and arguments[2].isdigit() else 1)
    faults = [("%s:%d: %s -> %s in: %s" % (f, SOURCES[f].count("\n", 0, at) + 1, o, n, line), f, o, n, at) for f, o, n, at, line in chosen(int(arguments[1]), only)]
else:
    faults = [(*x, None) for x in listed() if only in (None, Path(x[1]).stem) and any(one in x[0] for one in named.split("|"))]
    clean = True
    alone = judge("nothing", "", "", "")
    clean = False
    assert alone == set(), "tests fail without a fault: %s" % alone


def told(x):
    """Says at once what became of it: all of them take an hour."""
    r = judge(*x)
    print("%s: %s" % ("does not compile" if r is None else " ".join(sorted(r)) or "NOT NOTICED", x[0]), file=sys.stderr, flush=True)
    return r


with ThreadPoolExecutor(os.cpu_count()) as pool:
    results = list(pool.map(told, faults))
# Those of Attack measure time, and too much of it can come from the other runs. So once more, alone.
results = [judge(*x) if r == {"attack"} else r for x, r in zip(faults, results)]
compiled = [(x, r) for x, r in zip(faults, results) if r is not None]
missed = [x[0] for x, r in compiled if not r]
for x, r in compiled:
    if arguments[:1] != ["random"]:
        print("%-28s %s" % (" ".join(sorted(r)) or "NOT NOTICED", x[0]))
if arguments[:1] == ["random"]:
    print("\n".join("not noticed: " + m for m in missed))
elif len(compiled) < len(faults):
    print("do not compile: " + "; ".join(x[0] for x, r in zip(faults, results) if r is None))
print("%d faults: %d noticed, by the random modules %d, by the official tests %d, by those of Stacks %d, Safety %d, Use %d, Branches %d, Wasi %d, Attack %d and AttackFiles %d%s; %d not noticed; %d do not compile" % (
    len(faults), len(compiled) - len(missed), *(sum(kind in r for _, r in compiled) for kind in ("random", "official", "stacks", "safety", "use", "branches", "wasi", "attack", "files")), "" if every else ", each of what was left", len(missed), len(faults) - len(compiled)))
sys.exit(1 if arguments[:1] != ["random"] and (missed or len(compiled) < len(faults)) else 0)
