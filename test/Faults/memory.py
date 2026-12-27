#!/usr/bin/env python3
"""memory.py [-name TEXT]: plants the faults of faults-memory.txt in copies of the project and looks whether test/NoMemory notices them. One at a time, for each uses all cores: about ten minutes. plant.py does the same for the rest of the core."""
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
from find_code import find, replace  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))
cache.mkdir(parents=True, exist_ok=True)
named = sys.argv[sys.argv.index("-name") + 1] if "-name" in sys.argv else ""
faults = [("nothing", None, "", "")]
for block in (project / "test/Faults/faults-memory.txt").read_text(encoding="utf-8").split("\n\n")[1:]:
    name, file, old, new = (x.replace("\\n", "\n") for x in block.strip("\n").split("\n"))
    if not find((project / file).read_text(encoding="utf-8"), old[2:]):
        sys.exit("the code has changed, and this fault has no place any more: " + name)
    if named in name:
        faults.append((name, file, old[2:], new[2:]))

missed = 0
for name, file, old, new in faults:
    with tempfile.TemporaryDirectory(prefix="nomemory-fault.", dir=cache) as folder:
        for part in ("src", "plugins/components/host", "plugins/files", "test/NoMemory", "test/Random", "test/Safety"):
            shutil.copytree(project / part, Path(folder) / part, ignore=shutil.ignore_patterns("bin", "obj"))
        for one in project.glob("Directory.*"):
            shutil.copy(one, folder)
        if file:
            place = Path(folder) / file
            place.write_text(replace(place.read_text(encoding="utf-8"), old, new, once=False), encoding="utf-8")
        r = subprocess.run([Path(folder) / "test/NoMemory/run.sh", "2"], capture_output=True, text=True, errors="replace")
    said = r.stdout + r.stderr
    if "error CS" in said:
        print("DOES NOT COMPILE %s: %s" % (name, said.strip()[:300]), flush=True)
        missed += 1
    elif (r.returncode == 0) == (file is not None):
        print("%s: %s" % ("NOT NOTICED" if file else "FAILS WITHOUT A FAULT", name), "" if file else said[-1500:], flush=True)
        missed += 1
    else:
        first = next((x for x in said.split("\n") if "WRONG" in x), "")
        print("%s: %s" % ("noticed" if file else "right", name), first[:140], flush=True)
print("%d faults, %d not noticed" % (len(faults) - 1, missed))
sys.exit(1 if missed else 0)
