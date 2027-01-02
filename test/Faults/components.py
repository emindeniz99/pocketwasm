#!/usr/bin/env python3
"""components.py [random COUNT [SEED]] [-only PART] [-name TEXT]: plants faults in copies of src/PocketWasm.Components and looks whether test/Components, test/ComponentPrograms and the attack on components notice them.

Without "random": the faults of faults-components.txt, all of which have to be noticed; ends with 1 when one gets through. About two minutes.
random COUNT: so many small changes at places chosen by SEED. It prints those that nobody noticed: some change nothing that can be seen, the others show what no test covers.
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

here = Path(__file__).resolve().parent
project = here.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find, replace  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
cache.mkdir(parents=True, exist_ok=True)
sdk = Path(os.path.realpath(shutil.which("dotnet"))).parent
csc = sorted(sdk.glob("sdk/*/Roslyn/bincore/csc.dll"))[-1]
references = sorted(sdk.glob("packs/Microsoft.NETCore.App.Ref/*/ref/net10.0"))[-1]
CODE = {f.name: f.read_text() for f in sorted((project / "src/PocketWasm.Components").glob("*.cs"))}
CORE = sorted((project / "src/PocketWasm").glob("*.cs"))
SETTINGS = '{"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}, "configProperties": {"System.Globalization.Invariant": true, "System.Runtime.TieredPGO": false}}}'


def build(out, sources, *arguments):
    command = ["dotnet", csc, "-nologo", "-optimize+", "-langversion:9.0", "-warn:0", "-define:WASM_COMPONENTS;WASM_SOCKETS;NET", "-out:%s" % out, *arguments, *["-r:%s" % d for d in references.glob("*.dll")], *sources]
    r = subprocess.run(command, capture_output=True, text=True)
    return r.stdout.strip().split("\n")[0] if r.returncode else None


def library(folder, file=None, change=None):
    sources = list(CORE)
    for name, text in CODE.items():
        (folder / name).write_text(change if name == file else text)
        sources.append(folder / name)
    return build(folder / "PocketWasm.dll", sources, "-target:library")


def run(folder, *command):
    try:
        return subprocess.run(["dotnet", folder / command[0], *map(str, command[1:])], capture_output=True, timeout=60, env={**os.environ, "DOTNET_GCHeapHardLimit": "0x40000000"}).returncode == 0
    except subprocess.TimeoutExpired:
        return False


def judge(name, file, old, new, place=None):
    """Which tests notice it: a name, "" for none, or None when it does not compile."""
    with tempfile.TemporaryDirectory(prefix="fault.", dir="/dev/shm" if os.access("/dev/shm", os.W_OK) else cache, ignore_cleanup_errors=True) as folder:
        folder = Path(folder)
        change = None
        if file:
            text = CODE[file]
            change = replace(text, old, new, once=False) if place is None else text[:place] + new + text[place + len(old):]
        if library(folder, file, change):
            return None
        for one in made:
            shutil.copy(one, folder)
        (folder / "files").mkdir()
        official = [str(tests), "-known", project / "test/Components/known.txt"]
        for kind, command in (
                ("host", ["components.dll", "host", str(tests) + "-own/host.wasm"]),
                ("own", ["components.dll", str(tests) + "-own", "-words"]),
                ("official", ["components.dll", *official]),
                ("bombs", ["components.dll", "bombs"]),
                ("hostile", ["components.dll", "hostile", str(tests) + "-own/hostile"]),
                ("programs", ["programs.dll", *programs[:4], folder / "files", *programs[5:7], "3-", "rust", "1-c-"]),
                ("attack", ["attack.dll", project / "test/AttackAround/known.txt", attack, "borders", "strangers", "slow", "hog"])):
            if not run(folder, *command):
                return kind
    return ""


def listed():
    r = []
    for block in (here / "faults-components.txt").read_text().split("\n\n"):
        lines = [x for x in block.split("\n") if x and not x.startswith("#")]
        if lines:
            assert len(lines) == 4, block
            r.append((lines[0], lines[1], *(x[2:].replace("\\n", "\n") for x in lines[2:])))
    gone = [name for name, file, old, _ in r if not find(CODE[file], old)]
    if gone:
        sys.exit("the code has changed, and these faults have no place any more: " + "; ".join(gone))
    return r


SWAPS = [("<=", "<"), (">=", ">"), (" < ", " <= "), (" > ", " >= "), ("==", "!="), ("!=", "=="), (" + ", " - "), (" - ", " + "), (" & ", " | "), (" | ", " & "), (" && ", " || "), (" || ", " && "), ("<<", ">>"), (">>", "<<"), ("++", "--"), (" * ", " + "), ("true", "false"), ("false", "true"), ("(uint)", "(int)")]


def chosen(count, only):
    """Places in the code, and a small change at each."""
    places = []
    for name, text in CODE.items():
        if only and name != only + ".cs":
            continue
        for line in re.finditer(r"[^\n]*\n", text):
            code = line[0].split("//")[0]
            if code.strip().startswith(("#", "using", "const string")) or "Fail." in code:
                continue
            for old, new in SWAPS:
                places += [(name, old, new, line.start() + m.start(), line[0].strip()) for m in re.finditer(re.escape(old), code)]
            if re.fullmatch(r"\s*[^{}]*;\s*", code) and not re.match(r"\s*(int|long|return|break|goto|var|bool|public|internal|readonly|private)\b", code):
                places.append((name, code.strip(), ";", line.start() + len(code) - len(code.lstrip()), line[0].strip()))
    return random.sample(places, min(count, len(places)))


arguments = sys.argv[1:]
only = arguments[arguments.index("-only") + 1] if "-only" in arguments else None
named = arguments[arguments.index("-name") + 1] if "-name" in arguments else ""
printed = lambda *command, **more: subprocess.run([str(x) for x in command], check=True, capture_output=True, text=True, env={**os.environ, **more}).stdout.strip()
tests = printed("python3", project / "test/Components/prepare.py")
programs = printed(project / "test/ComponentPrograms/run.sh", FILL="1").split()
attack = printed(project / "test/AttackAround/build.sh", ONLY="comp").split("\n")[-1] + "/components"
made = []
with tempfile.TemporaryDirectory(prefix="made.", dir=cache) as folder:
    folder = Path(folder)
    problem = library(folder)
    assert problem is None, problem
    around = project / "test/AttackAround"
    for name, sources in (("components", sorted((project / "test/Components").glob("*.cs"))), ("programs", sorted((project / "test/ComponentPrograms").glob("*.cs")) + [project / "test/Wasi/Raw.cs"]), ("attack", [around / "Tests.cs", around / "CompPart.cs"])):
        (folder / (name + ".runtimeconfig.json")).write_text(SETTINGS)
        problem = build(folder / (name + ".dll"), sources, "-r:%s" % (folder / "PocketWasm.dll"))
        assert problem is None, problem
        made += [folder / (name + ".dll"), folder / (name + ".runtimeconfig.json")]
    if arguments[:1] == ["random"]:
        random.seed(int(arguments[2]) if len(arguments) > 2 and arguments[2].isdigit() else 1)
        faults = [("%s:%d: %s -> %s in: %s" % (f, CODE[f].count("\n", 0, at) + 1, o, n, line), f, o, n, at) for f, o, n, at, line in chosen(int(arguments[1]), only)]
    else:
        faults = [x for x in listed() if only in (None, x[1][:-3]) and named in x[0]]
        alone = judge("nothing", "", "", "")
        assert alone == "", "tests fail without a fault: %s" % alone
    with ThreadPoolExecutor(min(4, os.cpu_count())) as pool:
        results = list(pool.map(lambda x: judge(*x), faults))
for x, r in zip(faults, results):
    if r is None or r == "" or arguments[:1] != ["random"]:
        if r is not None or arguments[:1] != ["random"]:
            print("%-14s %s" % ("NOT COMPILED" if r is None else r or "NOT NOTICED", x[0]))
missed, broken = results.count(""), results.count(None)
print("%d faults: %d noticed, %d not noticed, %d do not compile" % (len(faults), len(faults) - missed - broken, missed, broken))
sys.exit(1 if arguments[:1] != ["random"] and missed + broken else 0)
