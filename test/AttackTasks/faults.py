#!/usr/bin/env python3
"""faults.py [TEXT]: takes one protection after the other out of a copy of the project, as faults.txt says, and looks whether run.sh notices. Ends with 1 when one gets through. TEXT: only those with it in their title. Some three minutes."""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
project = here.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import replace  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))
cache.mkdir(parents=True, exist_ok=True)


def tried(block):
    title, part, name, *lines = block.strip().split("\n")
    old = " ".join(one[2:] for one in lines if one.startswith("< "))
    new = " ".join(one[2:] for one in lines if one.startswith(">")).strip()
    with tempfile.TemporaryDirectory(dir=cache) as folder:
        copy = Path(folder)
        for one in ("src", "plugins", "bench"):
            shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("bin", "obj", "node_modules"))
        file = copy / name
        file.write_text(replace(file.read_text(), old, new))
        r = subprocess.run([here / "run.sh", part], capture_output=True, text=True, env={**os.environ, "CORE": str(copy), "COUNT": "60"})
    said = [one for one in r.stdout.split("\n") if one.startswith("WRONG")]
    if "error CS" in r.stdout + r.stderr or r.returncode and not said:
        return False, f"NOT TRIED {title}: {(r.stdout + r.stderr)[-300:]}"
    return bool(said), f"{'noticed' if said else 'NOBODY NOTICED'} {title}: {len(said)}, {said[0][:110] if said else ''}"


blocks = [b for b in (here / "faults.txt").read_text().split("\n\n")[1:] if len(sys.argv) < 2 or sys.argv[1] in b.split("\n")[0]]
bad = 0
with ThreadPoolExecutor(3) as pool:
    for right, says in pool.map(tried, blocks):
        bad += not right
        print(says, flush=True)
print(f"{len(blocks)} faults, {bad} got through")
sys.exit(bad > 0)
