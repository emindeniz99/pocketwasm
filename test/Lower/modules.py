#!/usr/bin/env python3
"""modules.py LOWER FILE: what test/Random wrote, with each module of it through the program LOWER, and only the first memory for the game. Modules that the tool does not take are left out with their calls, and counted on stderr by its reason."""
import base64, collections, concurrent.futures, subprocess, sys

lower, file = sys.argv[1:]


def one(text):
    r = subprocess.run([lower, "-hide"], input=base64.b64decode(text), capture_output=True)
    return (base64.b64encode(r.stdout).decode(), None) if r.returncode == 0 else (None, r.stderr.decode()[:200].strip())


lines = open(file).read().split("\n")
todo = [k for k, line in enumerate(lines) if line[:2] in ("M\t", "G\t")]
why, out = collections.Counter(), {}
with concurrent.futures.ThreadPoolExecutor() as pool:
    for k, made in zip(todo, pool.map(lambda k: [one(x) for x in lines[k].split("\t")[2:]], todo)):
        bad = [m[1] for m in made if m[0] is None]
        out[k] = None if bad else "\t".join(lines[k].split("\t")[:2] + [m[0] for m in made])
        why.update(bad[:1])
good = True
for k, line in enumerate(lines):
    if k in out:
        good = out[k] is not None
        if good:
            print(out[k])
    elif line and (good or line[:2] == "D\t"):
        print(line)
for reason, n in why.most_common():
    print(n, "left out:", reason, file=sys.stderr)
