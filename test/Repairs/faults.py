#!/usr/bin/env python3
"""faults.py [-name TEXT]: plants the faults of faults.txt in copies of the sources and looks whether the test notices each one. Ends with 1 when one gets through. Two minutes."""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

if sys.argv[1:2] in (["-h"], ["-help"], ["--help"]):
    sys.exit(__doc__)

here = Path(__file__).resolve().parent
project = here.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))


def notice(fault, folder, modules):
    """The first thing that the test says is wrong, or None."""
    name, file, old, new = fault
    copy = Path(tempfile.mkdtemp(dir=folder))
    for one in ["src", "samples/repairs", "test/Repairs"]:
        shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin", "rust"))
    code = (copy / file).read_text(encoding="utf-8")
    places = list(find(code, old))
    if len(places) != 1:
        return "MISPLACED: stands there %d times" % len(places)
    (copy / file).write_text(code[:places[0][0]] + new + code[places[0][1]:], encoding="utf-8")
    made = subprocess.run(["dotnet", "build", copy / "test/Repairs", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", copy / "out"], capture_output=True, text=True)
    if made.returncode:
        return "MISPLACED: does not compile: " + next(line for line in made.stdout.split("\n") if "error" in line)[-200:]
    try:
        run = subprocess.run(["dotnet", copy / "out/repairs.dll", modules], capture_output=True, text=True, timeout=100)
    except subprocess.TimeoutExpired:
        return "it does not end"
    lines = (run.stdout + run.stderr).split("\n")
    return None if run.returncode == 0 else next((line for line in lines if line.startswith("WRONG") or "Unhandled" in line or "overflow" in line), lines[0])[:140]


def main():
    only = sys.argv[sys.argv.index("-name") + 1] if "-name" in sys.argv else ""
    faults = [(name, file, old[2:], new[2:]) for name, file, old, new in (block.strip("\n").split("\n") for block in (here / "faults.txt").read_text(encoding="utf-8").split("\n\n")[1:])]
    faults = [one for one in faults if only in one[0]]
    modules = subprocess.run([here / "run.sh"], env={**os.environ, "FILL": "1"}, capture_output=True, text=True, check=True).stdout.strip().split("\n")[-1]
    # Without Python, whose engine takes most of the time and shows nothing that the others do not.
    Path(modules, "python.wasm").unlink(missing_ok=True)
    folder = Path(tempfile.mkdtemp(prefix="repairs-faults.", dir=cache))
    through = 0
    with ThreadPoolExecutor(4) as pool:
        for fault, said in zip(faults, pool.map(lambda one: notice(one, folder, modules), faults)):
            through += said is None or said.startswith("MISPLACED")
            print("%s: %s" % (fault[0], said or "NOBODY NOTICED"), flush=True)
    print("%d faults, %d not noticed" % (len(faults), through))
    sys.exit(1 if through else 0)


main()
