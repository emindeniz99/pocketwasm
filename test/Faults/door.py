#!/usr/bin/env python3
"""door.py [-name TEXT]: plants the faults of faults-door.txt in copies of the two doors in unity/Samples and looks whether test/OpenDoor notices them, on .NET or, for those with "il2cpp", as a program of il2cpp with the stripping level High. Ends with 1 when one gets through.

About ten minutes. What it needs: test/OpenDoor/run.sh and il2cpp.sh.
"""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

if sys.argv[1:2] in (["-h"], ["-help"], ["--help"]):
    sys.exit(__doc__)
project = Path(__file__).resolve().parent.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find  # noqa: E402
folder = Path(tempfile.mkdtemp())
filled = Path(subprocess.run([project / "test/OpenDoor/run.sh"], capture_output=True, text=True, check=True, env={**os.environ, "FILL": "1"}).stdout.strip().split("\n")[-1])


def faults():
    for block in (project / "test/Faults/faults-door.txt").read_text(encoding="utf-8").split("\n\n")[1:]:
        name, file, old, new = block.strip("\n").split("\n")
        yield name, file, old[2:], new[2:]


def notice(fault):
    """None when the tests see nothing wrong, else what they said."""
    name, file, old, new = fault
    copy = Path(tempfile.mkdtemp(dir=folder))
    for one in ["src", "unity/Samples/OpenDoor", "unity/Samples/OpenDoorLarge", "test/OpenDoor", "plugins/guests/engines", "bench"]:
        shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin", "target"))
    (copy / "test/AttackAround").mkdir()
    shutil.copy(project / "test/AttackAround/Tests.cs", copy / "test/AttackAround")
    path = next((copy / "unity/Samples").glob("OpenDoor*/" + file))
    is_large = name.startswith("large")
    code = path.read_text(encoding="utf-8")
    at = code.find(old)
    places = list(find(code, old)) if file.endswith(".cs") else [(at, at + len(old))] * code.count(old)
    if len(places) != 1:
        return "MISPLACED: stands there %d times" % len(places)
    (a, b), = places
    code = code[:a] + new + code[b:]
    path.write_text(code, encoding="utf-8")
    try:
        if "il2cpp" in name:
            run = subprocess.run([copy / "test/OpenDoor/il2cpp.sh", "Experimental"], capture_output=True, text=True, timeout=900, env={**os.environ, "DOORS": "large" if is_large else "small"})
        else:
            made = subprocess.run(["dotnet", "build", copy / "test/OpenDoor/open-door.csproj", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-p:Door=" + ("DOOR_LARGE" if is_large else ""), "-o", copy / "program"], capture_output=True, text=True)
            if made.returncode:
                return "MISPLACED: does not compile: " + next(line for line in made.stdout.split("\n") if "error" in line)[-300:]
            files = copy / "files"
            shutil.copytree(filled, files)
            for one in [*(copy / "unity/Samples/OpenDoor").glob("*.txt"), *(copy / "unity/Samples/OpenDoorLarge").glob("more*.txt")]:
                shutil.copy(one, files)
            run = subprocess.run(["dotnet", copy / "program/Assembly-CSharp.dll", files], capture_output=True, text=True, timeout=300)
    except subprocess.TimeoutExpired:
        return "it does not end"
    if run.returncode == 0:
        return None
    lines = (run.stdout + run.stderr).split("\n")
    return next((line for line in lines if "WRONG" in line or "Unhandled" in line or "Aborted" in line or "Segmentation" in line), "no reason: " + lines[-2][:200])[:200]


some = [f for f in faults() if "-name" not in sys.argv or sys.argv[sys.argv.index("-name") + 1] in f[0]]
missed = 0
with ThreadPoolExecutor(3) as pool:
    for fault, said in zip(some, pool.map(notice, some)):
        good = said is not None and not said.startswith(("MISPLACED", "no reason"))
        missed += not good
        print("noticed" if good else "MISSED ", fault[0] + ":", said, flush=True)
print(len(some), "faults,", missed, "missed")
sys.exit(1 if missed else 0)
