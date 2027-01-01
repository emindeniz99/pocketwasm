#!/usr/bin/env python3
"""apps.py [-name TEXT]: plants the faults of faults-apps.txt in copies of tools/apps and looks whether its test notices them. Ends with 1 when one gets through.

About five minutes. What it needs: tools/apps/test/run.sh.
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
folder = Path(tempfile.mkdtemp())
known = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests")) / "languages/tools"
filled = folder / "filled"
filled.mkdir()
first = subprocess.run([project / "tools/apps/test/run.sh"], capture_output=True, text=True, env={**os.environ, "OUT": str(filled)})
if first.returncode:
    sys.exit("the test is wrong without a fault:\n" + first.stdout + first.stderr)


def faults():
    for block in (project / "test/Faults/faults-apps.txt").read_text(encoding="utf-8").split("\n\n")[1:]:
        name, file, old, new = block.strip("\n").split("\n")
        yield name, file, old[2:], new[2:]


def notice(fault):
    """None when the test sees nothing wrong, else what it said."""
    name, file, old, new = fault
    copy = Path(tempfile.mkdtemp(dir=folder))
    for one in ["src", "tools/apps", "tools/typescript", "test/Guests/expected", "docs", "unity/Samples", "samples/one-game", "samples/two-engines", "samples/try", "tools/page/examples", "tools/page/games"]:
        shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin", "target"))
    code = (copy / file).read_text(encoding="utf-8")
    if code.count(old) != 1:
        return "MISPLACED: stands there %d times" % code.count(old)
    (copy / file).write_text(code.replace(old, new), encoding="utf-8")
    out = copy / "out"
    made = subprocess.run(["dotnet", "build", copy / "tools/apps", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", out / "bin"], capture_output=True, text=True)
    if made.returncode:
        return "MISPLACED: does not compile: " + next(line for line in made.stdout.split("\n") if "error" in line)[-300:]
    for one in ["apps", "engines"]:
        (out / one).symlink_to(filled / one)
    env = {**os.environ, "OUT": str(out), "ENGINES": str(out / "engines"), "TSC": str(known / "typescript/package/lib/tsc.js"), "LUALS": str(known / "luals/bin/lua-language-server"), "PYRIGHT": str(known / "pyright/package/index.js")}
    try:
        run = subprocess.run(["node", copy / "tools/apps/test/test.mjs"], capture_output=True, text=True, timeout=300, env=env)
    except subprocess.TimeoutExpired:
        return "it does not end"
    if run.returncode == 0:
        return None
    return next((line for line in (run.stdout + run.stderr).split("\n") if "WRONG" in line or "Error" in line), "no reason")[:200]


some = [f for f in faults() if "-name" not in sys.argv or sys.argv[sys.argv.index("-name") + 1] in f[0]]
missed = 0
with ThreadPoolExecutor(2) as pool:
    for fault, said in zip(some, pool.map(notice, some)):
        good = said is not None and not said.startswith(("MISPLACED", "no reason"))
        missed += not good
        print("noticed" if good else "MISSED ", fault[0] + ":", said, flush=True)
shutil.rmtree(folder)
print(len(some), "faults,", missed, "missed")
sys.exit(1 if missed else 0)
