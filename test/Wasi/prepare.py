#!/usr/bin/env python3
"""prepare.py: fetches the official tests of WASI preview 1 by commit into the cache, and prints the folder with list.txt: for each test its file, the folder that it wants a copy of, the number it ends with, what it prints, its arguments, its variables.
Everything after the number is Base64 of UTF-8, with a comma between two."""
import base64, fcntl, json, os, subprocess
from pathlib import Path

COMMIT = "de056c60895ff589996da758c91200cda41feebe"
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests")) / ("wasi-testsuite-" + COMMIT[:8])
cache.mkdir(parents=True, exist_ok=True)
# Two at the same time: the second one waits, and finds what the first one made.
lock = open(cache / "lock", "w")
fcntl.flock(lock, fcntl.LOCK_EX)
if not (cache / ".git/FETCH_HEAD").exists():
    git = lambda *a: subprocess.run(["git", "-C", str(cache), *a], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    git("init", "-q")
    git("fetch", "-q", "--depth", "1", "https://github.com/WebAssembly/wasi-testsuite.git", COMMIT)
    git("checkout", "-q", "FETCH_HEAD")
code = lambda texts: ",".join(base64.b64encode(t.encode()).decode() for t in texts)
lines = []
for wasm in sorted(cache.glob("tests/*/testsuite/wasm32-wasip1/*.wasm")):
    said = wasm.with_suffix(".json")
    said = json.loads(said.read_text()) if said.exists() else {}
    if set(said) - {"args", "root", "env", "exit_code", "stdout", "stderr"}: raise SystemExit(f"{wasm}: a kind of test that this script does not know")
    lines.append("\t".join([str(wasm.relative_to(cache)), str(wasm.parent.relative_to(cache) / said["root"]) if said.get("root") else "", str(said.get("exit_code", 0)), code([said.get("stdout", "")]), code(["test.wasm"] + said.get("args", [])),
                            code([f"{k}={v}" for k, v in said.get("env", {}).items()])]))
(cache / "list.txt").write_text("\n".join(lines) + "\n")
print(cache)
