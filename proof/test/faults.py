#!/usr/bin/env python3
"""faults.py [WORD]: takes each repair that came out of a model back out of the C#, and breaks the calls that wait, one at a time. A test that says nothing then is none. WORD: only the faults with it in their name. Some ten minutes, in a copy of the project."""

import os
import shutil
import subprocess
import sys

here = os.path.dirname(os.path.abspath(__file__))
project = os.path.dirname(os.path.dirname(here))
sys.path.insert(0, os.path.join(project, "tools"))
from find_code import replace  # noqa: E402

copy = os.path.join(os.environ.get("TESTS", os.path.expanduser("~/.cache/csharp-wasm-core-tests")), "proof-fault")
HOST, CORE = "samples/scripts/host/", "src/WasmCore/"
# Its name, the part of disk.py that has to notice, the file, the code, and what stands there then.
FAULTS = [
    ("the good file is not flushed before the other one goes", "loader", CORE + "TwoPlaces.cs", 'if (good >= 0) KeptFile.Flush(path + "." + good);', ""),
    ("Write takes a file that is busy for none", "busy", CORE + "TwoPlaces.cs", "when (!writes && KeptFile.IsOfFiles(e))", "when (KeptFile.IsOfFiles(e))"),
    ("what is read is not flushed", "ended", HOST + "UnityGame.cs", "to.Flush(true);", ""),
    ("a file is not held while Loader reads", "busy", HOST + "UnityGame.cs", "held[i] = File.OpenRead(file);", "File.OpenRead(file).Dispose();"),
    ("a save that failed leaves its number", "fails", HOST + "UnityGame.cs", "versions.Remove(key);", ""),
    ("Give knows what was never saved", "fails", HOST + "DemoGame.cs", "owned.given = given; owned.bag = bag; owned.coins = coins;", ""),
    ("an event begins with a bag that nobody read", "busy", HOST + "DemoGame.cs", 'string kept = Load("demo.player");', 'isRead = true; string kept = Load("demo.player");'),
    ("the next reward is noted before the open one is over", "fails", HOST + "EventHost.cs", "GoOn(kept); Array.Resize(ref kept.ids", "Array.Resize(ref kept.ids"),
    ("two threads are both the first", "race", CORE + "Pause.cs", "lock (this)", ""),
    ("a plain call goes in at any time", "walk", CORE + "Pause.cs", "return standing == null ||", "return standing == null || x == null ||"),
    ("a call goes on while another one stands in the middle", "walk", CORE + "Pause.cs", "return standing == null ||", "return standing == null || x != null ||"),
    ("the pile has a gap", "walk", CORE + "Pause.cs", "if (x.Behind != null) x.Behind.Before = x.Before;", ""),
    ("a call that waits does not see that another one went on", "share", CORE + "Pause.cs", "(Group.Turns != Turns || Group.Came() != 1)", "Group.Came() != 1"),
    ("a look counts, so calls wake each other", "share", CORE + "Stacks.cs", "frames[d * 3 + 1] = 9; return true;", "group.Turns++; frames[d * 3 + 1] = 9; return true;"),
    ("a call waits for tasks that are gone", "share", CORE + "Pause.cs", "Group.Came() != 1", "Group.Came() == 2"),
    ("a trap ends the tasks of all calls", "share", CORE + "Stacks.cs", "if (one != null) group.Remove(one);", "if (one != null) { group.Remove(one); group.Stop(); }"),
    ("a task that begins does not count", "share", CORE + "Stacks.cs", "group.Set(one, null); group.Turns++;", "group.Set(one, null); if (one.First == null) group.Turns++;"),
    ("the list of paused calls has a wrong place", "walk", CORE + "Pause.cs", "apart[last.Apart = x.Apart] = last;", "apart[x.Apart] = last;"),
]

# It does harm only after a flush that failed, and disk.py leaves those out where the runtime does not say so.
FLUSHES = "a save that failed leaves its number"

through = tried = 0
for name, part, file, old, new in FAULTS:
    if sys.argv[1:] and sys.argv[1] not in name:
        continue
    shutil.rmtree(copy, ignore_errors=True)
    for folder in ("src", "samples/scripts", "tools/scripts/csharp", "unity/Components"):
        shutil.copytree(os.path.join(project, folder), os.path.join(copy, folder), ignore=shutil.ignore_patterns("bin", "obj", "node_modules"))
    path = os.path.join(copy, file)
    text = replace(open(path, encoding="utf-8").read(), old, new)
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)
    built = subprocess.run([here + "/build.sh"], env={**os.environ, "CORE": copy}, capture_output=True, text=True)
    if built.returncode:
        sys.exit("%s: does not build: %s" % (name, built.stderr[-500:]))
    said = subprocess.run([sys.executable, here + "/disk.py", built.stdout.strip(), part], capture_output=True, text=True)
    if not said.returncode and name == FLUSHES and "does not say so" in said.stdout:
        print("NOT TRIED   %s: this runtime does not say when a flush fails" % name, flush=True)
        continue
    tried += 1
    through += said.returncode == 0
    print("%s %s: %s" % ("noticed    " if said.returncode else "GOT THROUGH", name, (said.stdout.strip().split("\n") or [""])[0][:150]), flush=True)
shutil.rmtree(copy, ignore_errors=True)
print("%d faults, %d got through" % (tried, through))
sys.exit(1 if through or not tried and not sys.argv[1:] else 0)
