#!/usr/bin/env python3
"""hosts.py [-name TEXT]: plants the faults of faults-hosts.txt in copies of plugins/languages, plugins/extism and plugins/signatures and looks whether their tests on .NET notice them. Ends with 1 when one gets through.

Needs what test/Languages/run.sh, its parts hostile and libraries, test/Extism/run.sh and test/Signatures/run.sh have built: run test/check.sh and test/Extism/run.sh first, and not at the same time, because they write these files anew. Half a minute. plant.py does the same for the core.
"""
from concurrent.futures import ThreadPoolExecutor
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
built, work, words = cache / "languages/out", cache / "languages/work", project / "test/Languages/programs"


def faults():
    for block in (project / "test/Faults/faults-hosts.txt").read_text(encoding="utf-8").split("\n\n")[1:]:
        name, file, old, new = block.strip("\n").split("\n")
        yield name, file, old[2:], new[2:]


def commands(kind, program, extism, signed):
    """The runs that may notice a fault in this kind of file."""
    if kind == "extism":
        return [[program, *extism]]
    if kind == "signatures":
        return [[program, *signed]]
    return [[program, "hostile", "30"], [program, "numbers", work / "numbers.txt"], [program, "libraries", work / "side-main.wasm", work / "side.wasm", work / "parser.wasm", cache / "languages/tools/grammars/node_modules/tree-sitter-wasms/out"],
            [program, "run", "emscripten", built / "exceptions-env.wasm", words / "exceptions.txt"], [program, "run", "dart", built / "dart-later.wasm", work / "later.txt"]]


def notice(fault, folder, extism, signed):
    name, file, old, new = fault
    kind = file.split("/")[0] if file else fault[0]
    copy = Path(tempfile.mkdtemp(dir=folder))
    for one in ["src", "plugins", "test/Languages", "test/Extism", "test/Signatures", "test/Safety"]:
        shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin"))
    if old:
        path = copy / "plugins" / file
        code = path.read_text(encoding="utf-8")
        places = find(code, old)
        if len(places) != 1:
            return "stands there %d times" % len(places)
        path.write_text(code[:places[0][0]] + new + code[places[0][1]:], encoding="utf-8")
    test = {"languages": "Languages", "extism": "Extism", "signatures": "Signatures"}[kind]
    made = subprocess.run(["dotnet", "build", copy / "test" / test, "-c", "Release", "-v", "q", "-nologo", "-o", copy / "bin"], capture_output=True, text=True)
    if made.returncode:
        return "does not compile: " + next((l for l in made.stdout.split("\n") if "error" in l), "")
    for one in commands(kind, copy / "bin" / (test.lower() + ".dll"), extism, signed):
        try:
            if subprocess.run(["dotnet", *one], capture_output=True, timeout=120).returncode:
                return "noticed"
        except subprocess.TimeoutExpired:
            return "noticed"
    return "nobody noticed"


def main():
    wanted = sys.argv[2] if sys.argv[1:2] == ["-name"] else ""
    folder = tempfile.mkdtemp(prefix="hosts.", dir=cache)
    extism = subprocess.run([project / "test/Extism/run.sh"], env={**os.environ, "FILL": "1"}, capture_output=True, text=True, check=True).stdout.split()
    last = max(cache.glob("signatures.*/program"), key=lambda p: p.stat().st_mtime).parent
    signed = [last / "one.public", last / "two.public", *(last / (one + ".wasm") for one in ("ours", "theirs", "split-signed", "both") if (last / (one + ".wasm")).exists())]
    todo = [one for one in faults() if wanted in one[0]]
    with ThreadPoolExecutor(4) as pool:
        # Without a fault the tests have to pass, or what they notice says nothing.
        clean = list(pool.map(lambda kind: (kind, notice((kind, "", "", ""), folder, extism, signed)), ["languages", "extism", "signatures"]))
        said = list(pool.map(lambda one: (one[0], notice(one, folder, extism, signed)), todo))
    bad = [one for one in clean if one[1] != "nobody noticed"] + [one for one in said if one[1] != "noticed"]
    for name, what in bad:
        print("%s: %s" % (name, what))
    print("%d faults in the host files, %d noticed" % (len(said), sum(what == "noticed" for _, what in said)))
    sys.exit(bool(bad))


main()
