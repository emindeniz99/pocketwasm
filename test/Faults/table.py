#!/usr/bin/env python3
"""table.py GROUP [random COUNT [SEED]] [-name TEXT] [-part NAME,NAME] [-rest] [-jobs N]: which tests notice which fault, all of them and not only the first. For who wants to join or drop a test.
table.py GROUP -show: from what was run so far, for each part and each of its tests: how many faults it notices, and which ones nobody else does.

GROUP: host (samples/scripts/host, the loader and the files of saves), guests, components. The core has plant.py -every.
Without "random" the faults of the lists that GROUPS names, with it also COUNT small changes at places chosen by SEED.
Each fault goes into a copy of the project, and the scripts of the tests run there as they are. What came is written at once to table/GROUP.jsonl in the cache, so a second start goes on where the first one stopped. A changed test wants a new file. Hours.
-rest: each part only gets the faults that no part before it noticed, in the order of GROUPS: those to keep come first. A part at the end that then notices nothing is one that nobody misses for these faults. A small share of the time.
"""
from concurrent.futures import ThreadPoolExecutor
import collections
import json
import os
from pathlib import Path
import queue
import random
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time

project = Path(__file__).resolve().parent.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find  # noqa: E402

# Its sources, its lists of faults, and its parts: a name and the command.
GROUPS = {
    "host": (["samples/scripts/host/Event*.cs", "samples/scripts/host/Unity*.cs", "samples/scripts/host/DemoGame.cs", "src/WasmCore/Loader.cs", "src/WasmCore/TwoPlaces.cs", "src/WasmCore/KeptFile.cs"], ["test/World/faults.txt", "test/Faults/faults-events.txt"], {
        "host": "samples/scripts/host/run.sh", "around": "PARTS='loader host unity scripts' test/AttackAround/run.sh", "order": "test/AttackOrder/run.sh", "blocks": "test/AttackBlocks/run.sh", "live-game": "samples/live-game/run.sh", "way": "test/AttackWay/run.sh", "world": "test/World/run.sh 14400",
        **{x: "ONLY=%s test/AttackGuests2/run.sh" % x for x in ("money", "release", "week")}, "month": "test/Month/run.sh"}),
    "guests": (["src/WasmCore.Guests/*.cs", "src/WasmCore.Guests/Generator/*.cs", "unity/Samples/JavaScript/Sql.cs"], ["test/Faults/faults-guests.txt", "test/Faults/faults-sql.txt"], {
        "sql": "test/Sql/run.sh", "guests": "test/Guests/run.sh", "attack": "test/AttackGuests/run.sh", **{x: "ONLY=%s test/AttackGuests2/run.sh" % x for x in "names files plug js lua component scene two update joined accident partners week release money crowd many chaos".split()}}),
    "components": (["src/WasmCore.Components/*.cs", "plugins/components/host/Conv*.cs", "plugins/components/host/Component*.cs", "plugins/components/join/*.[ch]"], ["test/Faults/faults-components.txt", "test/Faults/faults-converter.txt"], {
        "components": "test/Components/run.sh", "programs": "test/ComponentPrograms/run.sh", "converter": "test/ComponentConverter/run.sh", "tasks": "test/AttackTasks/run.sh", "attack": "ONLY=comp PARTS=comp test/AttackAround/run.sh", "converter-tasks": "test/ComponentConverter/tasks.sh", "join": "test/AttackJoin/run.sh", "http": "test/WasiHttp/run.sh", "more": "test/WasiMore/run.sh"}),
}
if len(sys.argv) < 2 or sys.argv[1] not in GROUPS:
    sys.exit(__doc__)
group = sys.argv[1]
sources, lists, parts = GROUPS[group]
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))
home = cache / "table"
home.mkdir(parents=True, exist_ok=True)
results = home / (group + ".jsonl")
# What the tests write under one name: each copy of the project needs its own.
OWN = "around attack attack-guests attack-guests2 attack-join attack-tasks bin build.txt components converter lower obj scripts seconds started table tools".split()


def after(name, otherwise=None):
    return sys.argv[sys.argv.index(name) + 1] if name in sys.argv else otherwise


SWAPS = [("<=", "<"), (">=", ">"), (" < ", " <= "), (" > ", " >= "), ("==", "!="), ("!=", "=="), (" + ", " - "), (" - ", " + "), (" && ", " || "), (" || ", " && "), ("true", "false"), ("false", "true"), ("++", "--")]


def chosen(count, seed):
    places = []
    # FastLua.cs and FastQuickJs.cs are made by a tool, and a test compares them.
    for file in sorted(x for one in sources for x in project.glob(one) if not x.name.startswith("Fast")):
        text, name = file.read_text(encoding="utf-8"), str(file.relative_to(project))
        for line in re.finditer(r"[^\n]*\n", text):
            code = line[0].split("//")[0]
            if code.strip().startswith(("#", "using", "*", "/*")):
                continue
            for old, new in SWAPS:
                places += [(name, line.start() + m.start(), old, new) for m in re.finditer(re.escape(old), code)]
            places += [(name, line.start() + m.start(), m[0], str(int(m[0]) + 1)) for m in re.finditer(r"(?<![\w.\"])\d+(?![\w.\"])", code)]
            if re.fullmatch(r"\s*[^{}]*;\s*", code) and not re.match(r"\s*(int|long|return|break|goto|var|bool|public|internal|readonly|private|const)\b", code):
                places.append((name, line.start() + len(code) - len(code.lstrip()), code.strip(), ";"))
    for name, at, old, new in random.Random(seed).sample(places, min(count, len(places))):
        text = (project / name).read_text(encoding="utf-8")
        where = text.count("\n", 0, at) + 1
        yield "%s:%d: %s -> %s in: %s" % (name, where, old, new, text.split("\n")[where - 1].strip()), name, text[:at] + new + text[at + len(old):]


def listed():
    for one in lists:
        for block in (project / one).read_text(encoding="utf-8").split("\n\n"):
            lines = [x for x in block.split("\n") if x and not x.startswith("#")]
            if len(lines) != 4:
                continue
            name, file, old, new = lines[0], lines[1], *(x[2:].replace("\\n", "\n").replace("\\t", "\t") for x in lines[2:])
            path = project / file if (project / file).exists() else next((x for s in sources for x in project.glob(s) if x.name == file), None)
            text = path.read_text(encoding="utf-8") if path else ""
            places = find(text, old) if file.endswith(".cs") else [(text.find(old), text.find(old) + len(old))] * (old in text)
            if places:
                yield name, str(path.relative_to(project)), text[:places[0][0]] + new + text[places[0][1]:]
            else:
                print("no place: " + name, file=sys.stderr)


def show():
    noticed, all_of_them = collections.defaultdict(dict), set()
    for line in results.read_text().splitlines():
        r = json.loads(line)
        if r["fault"]:
            all_of_them.add(r["fault"])
            noticed[r["fault"]][r["part"]] = r["wrong"]
    print("%d faults, %d noticed" % (len(all_of_them), sum(any(x.values()) for x in noticed.values())))
    for f in sorted(f for f in noticed if not any(noticed[f].values())):
        print("nobody: " + f[:200])
    for part in parts:
        run = {f for f in noticed if part in noticed[f]}
        saw = {f for f in run if noticed[f][part]}
        alone = sorted(f for f in saw if not any(w for p, w in noticed[f].items() if p != part))
        print("\n%s: of %d faults it notices %d, and alone %d" % (part, len(run), len(saw), len(alone)))
        tests = collections.Counter(w for f in saw for w in noticed[f][part])
        only = collections.defaultdict(list)
        for f in alone:
            for w in noticed[f][part]:
                only[w].append(f)
        for f in alone:
            print("  alone: " + f[:200])
        for w, n in tests.most_common():
            print("  %4d, alone %2d  %s" % (n, len(only[w]), w[:150]))


def names(text):
    """The tests that said WRONG, without what they got, which changes with each run."""
    r = {re.sub(r"\d+", "N", re.split(r": (got|want|wanted) |: ", x[6:].strip())[0])[:120] for x in text.split("\n") if x.startswith("WRONG")}
    return sorted(r)[:60]


def copied(number):
    """A copy of the project and of the folder for builds, for one worker."""
    folder = Path(tempfile.mkdtemp(prefix="%s-%d." % (group, number), dir=home))
    for one in subprocess.run(["git", "-C", project, "ls-files", "-co", "--exclude-standard"], check=True, capture_output=True, text=True).stdout.splitlines():
        if (project / one).is_file():
            (folder / "project" / one).parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(project / one, folder / "project" / one)
    for one in ("tools/scripts/node_modules", "tools/scripts/panel/node_modules"):
        if (project / one).exists():
            (folder / "project" / one).symlink_to(project / one)
    (folder / "tests").mkdir()
    (folder / "tmp").mkdir()
    for one in cache.iterdir():
        if one.name not in OWN and not re.search(r"[.-][A-Za-z0-9_]{4,8}$", one.name) or re.match(r"(tests|component-programs|wasi|verifier|stack-switching|published|jco|sqlite|proposal)", one.name):
            (folder / "tests" / one.name).symlink_to(one)
    return folder


LIMIT = 900
# A build server lives on after its test, and the folder for temporary files goes.
NO_SERVERS = {"MSBUILDDISABLENODEREUSE": "1", "UseSharedCompilation": "false"}


def go(folder, command):
    out = folder / "said.txt"
    with open(out, "w") as to:
        p = subprocess.Popen(["bash", "-c", command], cwd=folder / "project", stdout=to, stderr=subprocess.STDOUT, start_new_session=True, env={**os.environ, "TESTS": str(folder / "tests"), "TMPDIR": str(folder / "tmp"), "WASM_OBJ": str(folder / "obj"), "DOTNET_GCHeapHardLimit": "0x80000000", **NO_SERVERS})
        try:
            code = p.wait(LIMIT)
        except subprocess.TimeoutExpired:
            code = None
        try:
            os.killpg(p.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
        p.wait()
    text = out.read_text(errors="replace")
    wrong = names(text)
    if code is None:
        wrong.append("TOO LONG")
    elif code and not wrong:
        # A test in it that ran out of time says nothing: look whether the machine had too much to do.
        last = [x for x in text.split("\n") if "error CS" in x or "Unhandled" in x or "FAILED" in x] or text.strip().split("\n")
        wrong.append("ENDS: " + " / ".join(last[-3:])[-300:])
    return wrong


if "-show" in sys.argv:
    show()
    sys.exit()
faults = [("", None, None), *listed()]
if "random" in sys.argv:
    more = [x for x in sys.argv[sys.argv.index("random") + 1:sys.argv.index("random") + 3] if x.isdigit()]
    faults += chosen(int(more[0]), int(more[1]) if len(more) > 1 else 1)
faults = [f for f in faults if not f[0] or after("-name", "") in f[0]]
wanted = after("-part", ",".join(parts)).split(",")
have = {(r["fault"], r["part"]): r["wrong"] for r in map(json.loads, results.read_text().splitlines())} if results.exists() else {}
jobs = int(after("-jobs", 3))
workers = queue.Queue()
with ThreadPoolExecutor(jobs) as pool:
    for one in pool.map(copied, range(jobs)):
        workers.put(one)


def test(fault):
    name, file, text = fault
    rest = "-rest" in sys.argv and name
    todo = [p for p in wanted if (name, p) not in have]
    if rest and any(have.get((name, p)) for p in wanted):
        return
    if not todo:
        return
    folder = workers.get()
    try:
        if file:
            (folder / "project" / file).write_text(text, encoding="utf-8")
        for part in todo:
            began = time.time()
            wrong = go(folder, parts[part])
            with open(results, "a") as to:
                to.write(json.dumps({"fault": name, "part": part, "seconds": round(time.time() - began), "wrong": wrong}) + "\n")
            # What does not compile is no fault: nobody else needs to look.
            if any("error CS" in x for x in wrong) or rest and wrong:
                break
        print("%s: %s" % (part if wrong else "NOBODY", name or "nothing planted"), flush=True)
    finally:
        if file:
            # With the time of now: MSBuild takes a file that is older than the last build for one that did not change, and what has the fault would stay.
            shutil.copy(project / file, folder / "project" / file)
        for one in (folder / "tmp").iterdir():
            shutil.rmtree(one, ignore_errors=True)
        workers.put(folder)


with ThreadPoolExecutor(jobs) as pool:
    list(pool.map(test, faults))
while not workers.empty():
    shutil.rmtree(workers.get(), ignore_errors=True)
show()
