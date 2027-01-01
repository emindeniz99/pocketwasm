#!/usr/bin/env python3
"""browser.py [random COUNT [SEED]] [-only PART] [-name TEXT]: plants faults in copies of src/PocketWasm/Counter.cs and Glue.cs, which let a browser run modules, and looks whether test/Browser/run.sh notices them.

Without "random": the faults of faults-browser.txt, all of which have to be noticed; ends with 1 when one gets through. Some minutes.
random COUNT: so many small changes at places chosen by SEED. It prints those that nobody noticed: some change nothing that can be seen, such as what a step costs, the others show what no test covers.
A change of the JavaScript, or of Browser.cs, only shows in a browser: test/Browser/web.sh.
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
CORE = {f.name: f.read_text() for f in sorted((project / "src/PocketWasm").glob("*.cs"))}
SETTINGS = '{"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}, "configProperties": {"System.Globalization.Invariant": true, "System.Runtime.TieredPGO": false}}}'


def judge(name, file, old, new, place=None):
    """Which modules show it, "" for none, or None when it does not compile."""
    with tempfile.TemporaryDirectory(prefix="fault.", dir="/dev/shm" if os.access("/dev/shm", os.W_OK) else cache, ignore_cleanup_errors=True) as folder:
        folder = Path(folder)
        sources = [project / "test/Browser/Program.cs"]
        for one, text in CORE.items():
            if one == file:
                text = replace(text, old, new, once=False) if place is None else text[:place] + new + text[place + len(old):]
            (folder / one).write_text(text)
            sources.append(folder / one)
        made = subprocess.run(["dotnet", csc, "-nologo", "-optimize+", "-langversion:9.0", "-warn:0", "-define:WASM_BROWSER", "-out:%s" % (folder / "browser.dll"), *["-r:%s" % d for d in references.glob("*.dll")], *sources], capture_output=True, text=True)
        if made.returncode:
            return None
        (folder / "browser.runtimeconfig.json").write_text(SETTINGS)
        for kind, arguments in KINDS:
            try:
                if subprocess.run(["dotnet", folder / "browser.dll", *arguments], capture_output=True, timeout=240, env={**os.environ, "DOTNET_GCHeapHardLimit": "0x60000000"}).returncode:
                    return kind
            except subprocess.TimeoutExpired:
                return kind + ", without an end"
        return ""


def listed():
    r = []
    for block in (here / "faults-browser.txt").read_text().split("\n\n"):
        lines = [x for x in block.split("\n") if x and not x.startswith("#")]
        if lines:
            assert len(lines) == 4, block
            r.append((lines[0], lines[1], *(x[2:] for x in lines[2:])))
    gone = [name for name, file, old, _ in r if not find(CORE[file], old)]
    if gone:
        sys.exit("the code has changed, and these faults have no place any more: " + "; ".join(gone))
    return r


SWAPS = [("<=", "<"), (">=", ">"), (" < ", " <= "), (" > ", " >= "), ("==", "!="), ("!=", "=="), (" + ", " - "), (" - ", " + "), (" && ", " || "), (" || ", " && "), ("++", "--"), (" * ", " + "), ("true", "false"), ("false", "true"), ("continue;", "break;"), ("break;", "continue;")]


def chosen(count, only):
    places = []
    for name in ("Counter.cs", "Glue.cs"):
        if only and name != only + ".cs":
            continue
        for line in re.finditer(r"[^\n]*\n", CORE[name]):
            code = line[0]
            if code.strip().startswith(("//", "#", "using")) or "///" in code:
                continue
            code = code.split("//")[0]
            for old, new in SWAPS:
                places += [(name, old, new, line.start() + m.start(), line[0].strip()) for m in re.finditer(re.escape(old), code)]
            places += [(name, m[0], hex(int(m[0], 0) + 1), line.start() + m.start(), line[0].strip()) for m in re.finditer(r"(?<![\w.\"\\])(0x[0-9A-F]+|\d+)(?![\w.\"])", code)]
            if re.fullmatch(r"\s*[^{}]*;\s*", code) and not re.match(r"\s*(int|long|return|break|goto|var|bool|public|internal|readonly|private|Made|const|for|List)\b", code):
                places.append((name, code.strip(), ";", line.start() + len(code) - len(code.lstrip()), line[0].strip()))
    return random.sample(places, min(count, len(places)))


arguments = sys.argv[1:]
only = arguments[arguments.index("-only") + 1] if "-only" in arguments else None
named = arguments[arguments.index("-name") + 1] if "-name" in arguments else ""
modules = Path(subprocess.run([project / "test/Browser/run.sh", "300", "7"], check=True, capture_output=True, text=True, env={**os.environ, "FILL": "1"}).stdout.strip())
KINDS = [("attacks", [modules / "attacks"]), ("official", [cache / "tests-3.0"]), ("random", [modules / "1.txt", modules / "2.txt"]), ("damaged", ["-damage", "3", "6000", modules / "1.txt", modules / "2.txt", cache / "tests-3.0"])]
is_random = arguments[:1] == ["random"]
if is_random:
    random.seed(int(arguments[2]) if len(arguments) > 2 and arguments[2].isdigit() else 1)
    faults = [("%s:%d: %s -> %s in: %s" % (f, CORE[f].count("\n", 0, at) + 1, o, n, line), f, o, n, at) for f, o, n, at, line in chosen(int(arguments[1]), only)]
else:
    faults = [(*x, None) for x in listed() if only in (None, x[1][:-3]) and named in x[0]]
assert judge("nothing", "", "", "") == "", "the tests fail without a fault"
with ThreadPoolExecutor(os.cpu_count()) as pool:
    results = list(pool.map(lambda x: judge(*x), faults))
for x, r in zip(faults, results):
    if not is_random or r == "":
        print("%-24s %s" % ("does not compile" if r is None else r or "NOT NOTICED", x[0]))
missed, broken = results.count(""), results.count(None)
print("%d faults: %d noticed, %d not noticed, %d do not compile" % (len(faults), len(faults) - missed - broken, missed, broken))
sys.exit(1 if not is_random and missed + broken else 0)
