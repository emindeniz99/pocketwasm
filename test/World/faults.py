#!/usr/bin/env python3
"""faults.py [-name TEXT]: plants the faults of faults.txt in copies of the sources and looks how soon the simulated world notices each one. Ends with 1 when one gets through.

Some five minutes, four at a time. It says which promise broke, in which world, and after how many player days.
"""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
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
from find_code import find  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))
WORLDS, AT_ONCE = 40, 4


def notice(fault, folder):
    """What the first world said that saw it, or None."""
    name, file, old, new = fault
    copy = Path(tempfile.mkdtemp(dir=folder))
    for one in ["src/WasmCore", "tools/scripts/csharp", "samples/scripts/host", "test/AttackAround"]:
        shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin"))
    shutil.copytree(here, copy / "test/World", ignore=shutil.ignore_patterns("obj", "bin"))
    code = (copy / file).read_text(encoding="utf-8")
    places = list(find(code, old))
    if len(places) != 1:
        return "MISPLACED: stands there %d times" % len(places)
    (copy / file).write_text(code[:places[0][0]] + new + code[places[0][1]:], encoding="utf-8")
    made = subprocess.run(["dotnet", "build", copy / "test/World", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", copy / "out"], capture_output=True, text=True)
    if made.returncode:
        return "MISPLACED: does not compile: " + next(line for line in made.stdout.split("\n") if "error" in line)[-200:]
    for world in range(1, WORLDS + 1):
        said = subprocess.run(["dotnet", copy / "out/world.dll", folder, "run", str(world), "1"], capture_output=True, text=True).stdout
        wrong = [line for line in said.split("\n") if line.startswith("WRONG")]
        if wrong:
            rule = re.match(r"WRONG (\S+) ([^:]*)", wrong[0])
            return "world %d, %d of 30 players: %s" % (world, len(wrong), rule[2])
    return None


def main():
    only = sys.argv[sys.argv.index("-name") + 1] if "-name" in sys.argv else ""
    faults = [(name, file, old[2:], new[2:]) for name, file, old, new in (block.strip("\n").split("\n") for block in (here / "faults.txt").read_text(encoding="utf-8").split("\n\n")[1:])]
    faults = [one for one in faults if only in one[0]]
    cache.mkdir(parents=True, exist_ok=True)
    folder = Path(tempfile.mkdtemp(prefix="world-faults.", dir=cache))
    subprocess.run(["node", "--no-warnings", here / "modules.mjs", project, folder], check=True)
    through = 0
    with ThreadPoolExecutor(AT_ONCE) as pool:
        for fault, said in zip(faults, pool.map(lambda one: notice(one, folder), faults)):
            through += said is None or said.startswith("MISPLACED")
            print("%s: %s" % (fault[0], said or "NOBODY NOTICED"), flush=True)
    print("%d faults, %d not noticed" % (len(faults), through))
    sys.exit(1 if through else 0)


main()
