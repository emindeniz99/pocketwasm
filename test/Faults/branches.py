#!/usr/bin/env python3
"""branches.py [COUNT [SEED]] [-only FILES] [-all] [-quiet OUTPUT]: does a test notice when a branch of Tiny goes the wrong way? test/coverage.sh says that the tests take each one, and not that anybody looks at what follows.

Each fault takes one place out of the code that test/coverage.sh counts: a jump always goes the other way, a comparison always gives the other value, a case of a switch does what the next one does. SQLite's makers call it a test of the tests.
The faults go into the finished DLL (Coverage/Program.cs -plant), which takes a moment, and only the tests that come to that place run on it, the fastest first, until one ends with an error or takes far too long.
COUNT faults that SEED chooses, or all with -all: some hours. The cells of the main loop are not among them (Store.Run), for tools of their own look at those. -only: faults in files whose name has that regular expression. -quiet: only those that nobody noticed in an earlier run, whose output is in that file, to see what new tests do. Prints those that nobody noticed: some change nothing that can be seen.
Needs what test/coverage.sh needs. Ends with 0.
"""
from concurrent.futures import ThreadPoolExecutor
import collections
import os
from pathlib import Path
import random
import re
import shutil
import sys
import tempfile
import threading
import time

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parent / "Coverage"))
if sys.argv[1:2] in (["-h"], ["-help"], ["--help"]):
    sys.exit(__doc__)
import tiny  # noqa: E402

numbers = [a for a in sys.argv[1:] if a.isdigit()]
COUNT, SEED = int(numbers[0]) if numbers else 300, int(numbers[1]) if len(numbers) > 1 else 1
ONLY = sys.argv[sys.argv.index("-only") + 1] if "-only" in sys.argv else ""

# Who comes to each place, and how long it takes. The loop of phones is the same loop.
runs = {r[0]: r for r in tiny.RUNS if "TWICE" not in r[3]}
measured = tiny.each(list(runs.values()), tiny.measure)
if not all(good for _, good, _, _ in measured):
    sys.exit("the tests fail without a fault")
seconds = {name: taken for name, _, taken, _ in measured}
seen = {name: covered for name, _, _, covered in measured}
builds = {"core": (tiny.core, [n for n in runs if runs[n][1]]), "editor": (tiny.work / "editor/bin", ["unity-editor"]), "player": (tiny.work / "player/bin", ["unity-player"])}

faults = []  # build, number, what, the tests that come there
known = set()
for build, (folder, names) in builds.items():
    for number, what in enumerate((folder / "places.txt").read_text().splitlines()):
        kind, file, line, column, method, *more = what.split("\t")
        if kind == "statement" or method == "Store.Run" or not re.search(ONLY, file) or build != "core" and not file.startswith(("WasmBehaviour", "WasmSavedStart")) or what in known:
            continue
        there = sorted((n for n in names if seen[n][number]), key=seconds.get)
        if there:  # the others have their reason in Coverage/why.txt
            known.add(what)
            faults.append((build, number, what, there))
all_of_them = len(faults)


def told(fault):
    kind, file, line, column, method, *more = fault[2].split("\t")
    source = next(d / file for d in (tiny.project / "src/PocketWasm", tiny.project / "unity/Components") if (d / file).exists()).read_text().splitlines()
    return "%s:%s %s: never %s %s\n    %s" % (file, line, method, kind, " ".join(more), source[int(line) - 1].strip())


if "-quiet" in sys.argv:
    # Lines move, so without their number. What an instruction reads may have another one too.
    def key(text):
        return re.sub(r"(\.cs):\d+|\bV\d+\b", r"\1", text)

    earlier = {key(x) for x in re.findall(r"(?m)^(?:quiet: )?(\S+\.cs:\d+ .*: never .*\n    .*)$", Path(sys.argv[sys.argv.index("-quiet") + 1]).read_text())}
    faults = [f for f in faults if key(told(f)) in earlier]
elif "-all" not in sys.argv:
    faults = random.Random(SEED).sample(faults, min(COUNT, len(faults)))
tiny.say("%d places, %d faults" % (all_of_them, len(faults)))

planted = tiny.work / "planted"
for build, dll, folders in (("core", tiny.plain / "core/PocketWasm.dll", [tiny.project / "src/PocketWasm"]), ("editor", tiny.work / "editor/plain/check.dll", None), ("player", tiny.work / "player/plain/check.dll", None)):
    folders = folders or [tiny.work / "package/Runtime", tiny.work / "package/Components"]
    own = [str(f[1]) for f in faults if f[0] == build]
    # Some hundred at a time, by as many processes as there are cores.
    parts = [own[i:i + 100] for i in range(0, len(own), 100)]
    with ThreadPoolExecutor(os.cpu_count()) as pool:
        list(pool.map(lambda part: tiny.done("dotnet", tiny.tool / "coverage.dll", "-plant", dll, planted / build, *folders, "--", *part), parts))
tiny.say("planted")

local, count, alone, folders = threading.local(), 0, threading.Lock(), []


def place():
    """A folder for each thread, with a copy of the programs."""
    if not hasattr(local, "folder"):
        # In memory when there is any: the tests of files wait for the disk after each change.
        local.folder = Path(tempfile.mkdtemp(prefix="fault.", dir="/dev/shm" if os.access("/dev/shm", os.W_OK) else tiny.work))
        folders.append(local.folder)
        shutil.copytree(tiny.core, local.folder / "core")
        for one in ("editor", "player"):
            shutil.copytree(tiny.work / one / "plain", local.folder / one)
        local.turn = 0
    return local.folder


def notice(fault, names, limit=3):
    build, number, what, _ = fault
    folder = place()
    dll = planted / build / str(number)
    shutil.copy(next(dll.iterdir()), folder / build)
    for name in names:
        local.turn += 1
        empty = folder / ("run%d" % local.turn)
        empty.mkdir()
        good = tiny.go(runs[name], folder / build, empty.with_suffix(".txt"), 20 + limit * seconds[name], empty, empty)
        shutil.rmtree(empty, ignore_errors=True)
        empty.with_suffix(".txt").unlink()
        if not good:
            return name
    return None


def test(fault):
    global count
    who = notice(fault, [n for n in fault[3] if n not in tiny.TIMED])
    with alone:
        count += 1
        if who is None:
            print("quiet: " + told(fault), file=sys.stderr, flush=True)
        if count % 50 == 0:
            tiny.say("%d of %d" % (count, len(faults)))
    return who


with ThreadPoolExecutor(os.cpu_count()) as pool:
    who = list(pool.map(test, faults))
# Those with a clock run alone, and only for what is left.
who = [w or notice(f, [n for n in f[3] if n in tiny.TIMED]) for w, f in zip(who, faults)]
table = collections.defaultdict(lambda: [0, 0])
quiet = []
for fault, name in zip(faults, who):
    kind, file, line, column, method, *more = fault[2].split("\t")
    table[file][0] += name is not None
    table[file][1] += 1
    if name is None:
        quiet.append(told(fault))
for folder in folders:
    shutil.rmtree(folder, ignore_errors=True)
print("NOT NOTICED:\n" + "\n".join(sorted(quiet)) if quiet else "each fault is noticed")
for file, (a, b) in sorted(table.items()):
    print("%-22s %5d of %5d" % (file, a, b))
print("%d of %d faults are noticed, of %d places" % (sum(w is not None for w in who), len(who), all_of_them))
