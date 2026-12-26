#!/usr/bin/env python3
"""guests.py [-name TEXT]: plants the faults of faults-guests.txt in copies of src/WasmCore.Guests and plugins/guests and looks whether test/Guests notices them on .NET. Ends with 1 when one gets through.

About four minutes, three at a time. plant.py does the same for the core.
"""
from concurrent.futures import ThreadPoolExecutor
import filecmp
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

project = Path(__file__).resolve().parent.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))
published = Path(os.environ.get("BENCH", Path.home() / ".cache/csharp-wasm-core-bench")) / "modules/quickjs.wasm"


def faults():
    for block in (project / "test/Faults/faults-guests.txt").read_text(encoding="utf-8").split("\n\n")[1:]:
        name, file, old, new = block.strip("\n").split("\n")
        yield name, file, old[2:], new[2:]


def notice(fault, folder, filled):
    """None when the tests see nothing wrong, else what they said."""
    name, file, old, new = fault
    copy = Path(tempfile.mkdtemp(dir=folder))
    for one in ["src", "plugins/guests", "test/Guests"]:
        shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin", "target"))
    if old:
        path = copy / file
        code = path.read_text(encoding="utf-8")
        if file.endswith(".cs"):
            places = [(a, b) for a, b in find(code, old)]
        else:
            at = code.find(old)
            places = [(at, at + len(old))] * (code.count(old))
        if len(places) != 1:
            return "MISPLACED: stands there %d times" % len(places)
        path.write_text(code[:places[0][0]] + new + code[places[0][1]:], encoding="utf-8")
    modules = copy / "modules"
    shutil.copytree(filled, modules)
    engines = {"quickjs.c": ["quickjs"], "lua.c": ["lua"], "guest.h": ["quickjs", "lua"]}.get(Path(file).name, [])
    for engine in engines:
        made = subprocess.run([copy / "plugins/guests/build.sh", engine, *([published] if engine == "quickjs" else []), modules / (engine + ".wasm")], capture_output=True, text=True)
        if made.returncode:
            return "MISPLACED: does not compile: " + (made.stdout + made.stderr)[-300:]
    program = copy / "program"
    made = subprocess.run(["dotnet", "build", copy / "test/Guests", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", program], capture_output=True, text=True)
    if made.returncode:
        wrong = [line for line in made.stdout.split("\n") if "error" in line]
        # The generated code can be wrong, which is as good as a test.
        return "the build" + wrong[0].split("error")[1][:150] if "Generator" in file and ("Guests.g.cs" in made.stdout or "GUEST" in wrong[0]) else "MISPLACED: does not compile: " + wrong[0][-300:]
    files = copy / "files"
    files.mkdir()
    subprocess.run(["dotnet", program / "guests.dll", "files", files], check=True)
    _, other, missing = filecmp.cmpfiles(files, copy / "test/Guests/expected", os.listdir(files), shallow=False)
    if other or missing:
        return "the files for guests: " + ", ".join(other + missing)
    try:
        run = subprocess.run(["dotnet", program / "guests.dll", modules], capture_output=True, text=True, timeout=240)
    except subprocess.TimeoutExpired:
        return "it does not end"
    if run.returncode == 0:
        return None
    lines = (run.stdout + run.stderr).split("\n")
    return next((line for line in lines if line.startswith("WRONG") or "Unhandled" in line), lines[0])[:160]


def main():
    only = sys.argv[2] if len(sys.argv) > 2 else ""
    filled = subprocess.run([project / "test/Guests/run.sh"], env={**os.environ, "FILL": "1"}, capture_output=True, text=True, check=True).stdout.strip().split("\n")[-1]
    with tempfile.TemporaryDirectory(dir=cache) as folder:
        if not only and (said := notice(("", "", "", ""), folder, filled)):
            sys.exit("without a fault the tests say: " + said)
        chosen = [f for f in faults() if only in f[0]]
        with ThreadPoolExecutor(3) as pool:
            results = list(pool.map(lambda f: print(".", end="", flush=True) or notice(f, folder, filled), chosen))
    print()
    missed = 0
    for (name, *_), said in zip(chosen, results):
        bad = said is None or said.startswith("MISPLACED")
        missed += bad
        print("%s %s: %s" % ("MISSED " if bad else "noticed", name, said or "the tests see nothing"))
    print("%d faults, %d missed" % (len(chosen), missed))
    sys.exit(1 if missed else 0)


main()
