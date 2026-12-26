#!/usr/bin/env python3
"""wasmtime.py FILE.wast [MOST]: runs the programs that `comp async` made in wasmtime, and prints each one where it does something else. WASMTIME: the program, 52 or newer. Each instance is one line and its assertion the next."""
import collections, os, re, subprocess, sys

W = os.environ.get("WASMTIME", "wasmtime")
FLAGS = "component-model-async=y,component-model-more-async-builtins=y,component-model-async-stackful=y,component-model-threading=y,component-model-error-context=y"
WHO = {0: "main", 1: "other", 2: ""}
OPS = ["stream.new", "future.new", "stream.read", "stream.write", "future.read", "future.write", "cancel stream.read", "cancel stream.write", "cancel future.read", "cancel future.write", "cancel stream.read sync", "cancel stream.write sync",
       "cancel future.read sync", "cancel future.write sync", "drop stream reader", "drop stream writer", "drop future reader", "drop future writer", "set.new", "join", "poll", "wait", "set.drop", "subtask.cancel", "subtask.cancel sync", "subtask.drop",
       "stream.read sync", "stream.write sync", "backpressure.inc", "backpressure.dec"]
CALLS = ["give stream", "give future", "take stream", "take future", "call task async", "call task", "yield"]

THREAD = ["", "new", "resume-later", "suspend", "suspend-then-resume", "yield-then-resume", "suspend-then-promote", "yield-then-promote", "yield", "index", "read", "write"]

def show(numbers):
    if len(numbers) == 128: return " | ".join("; ".join("%s %d" % (THREAD[numbers[k * 32 + i]], numbers[k * 32 + i + 1]) for i in range(0, 32, 2) if numbers[k * 32 + i]) for k in range(4))
    r = []
    for i in range(0, len(numbers) - 4, 5):
        who, what, a, b, c = numbers[i:i + 5]
        r.append((WHO[who] + " " + (CALLS if who == 2 else OPS)[what] + " %d %d %d" % (a, b, c)).strip())
    return "; ".join(r)

file, most = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 200
lines = open(file).read().split("\n"); kinds = collections.OrderedDict(); wrong = 0; total = sum(l.startswith("(assert") for l in lines)
work = file + ".rest"
while wrong < most:
    open(work, "w").write("\n".join(lines))
    p = subprocess.run([W, "wast", "-W", FLAGS, work], capture_output=True, text=True, timeout=300)
    if p.returncode == 0: break
    at = re.search(r"\.rest:(\d+)", p.stderr)
    if not at: print(p.stderr[:2000]); sys.exit(2)
    i = int(at.group(1)) - 1
    if not lines[i].startswith("(assert"): print("line", i + 1, lines[i][:200], p.stderr[:1000]); sys.exit(2)
    wrong += 1
    ours = lines[i].split(";; ")[-1] if ";; " in lines[i] else "a result"
    said = p.stderr.split("Caused by:")[-1].split("\n", 2)[-1].strip().split("\n"); said = said[0] if said else ""
    key = "here: %s | wasmtime: %s" % (re.sub(r"\d+", "N", ours)[:90], re.sub(r"\d+", "N", said)[:110])
    kinds.setdefault(key, []).append((show([int(x) for x in re.findall(r"u8\.const (\d+)", lines[i])]), ours, " ".join(said)[:300] if False else p.stderr[-700:]))
    lines[i - 1] = lines[i] = ""
print("%d programs, %d differ" % (total, wrong))
for key, all in kinds.items():
    all.sort(key=lambda x: len(x[0])); print("\n%d times %s\n  shortest: %s\n  %s" % (len(all), key, all[0][0], all[0][2].replace("\n", " ")[-400:]))
sys.exit(1 if wrong else 0)
