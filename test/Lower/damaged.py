#!/usr/bin/env python3
"""damaged.py LOWER FILE...: the damaged modules that test/Random wrote with the part "damage" ("D" lines), through the program LOWER. It has to say no (1) or to make a valid module, and nothing else: no crash, not more than two seconds."""
import base64, collections, concurrent.futures, subprocess, sys

lower, files = sys.argv[1], sys.argv[2:]
features = "--features=mvp,mutable-global,sign-extension,saturating-float-to-int,multi-value,bulk-memory,reference-types,extended-const"


def one(line):
    _, number, text, verdict = line.rstrip("\n").split("\t")[:4]
    wasm = base64.b64decode(text)
    try:
        r = subprocess.run([lower], input=wasm, capture_output=True, timeout=2)
    except subprocess.TimeoutExpired:
        return "WRONG " + number + ": takes too long"
    if r.returncode == 1:
        said = r.stderr.decode(errors="replace").strip()
        return "refused" if verdict != "1" or "not known here" in said or "cannot" in said else "refused, and V8 takes it: " + said[:100]
    if r.returncode != 0:
        return "WRONG " + number + ": ends with " + str(r.returncode) + " " + r.stderr.decode(errors="replace")[:300]
    v = subprocess.run(["wasm-tools", "validate", features, "-"], input=r.stdout, capture_output=True)
    return "WRONG " + number + ": makes one that is not valid: " + v.stderr.decode(errors="replace")[:300].replace("\n", " ") if v.returncode else "translated"


lines = [line for file in files for line in open(file) if line.startswith("D\t")]
with concurrent.futures.ThreadPoolExecutor() as pool:
    all = collections.Counter(pool.map(one, lines))
bad = sorted(x for x in all if x.startswith("WRONG"))
for x in bad[:10]:
    print(x)
other = sum(n for x, n in all.items() if x.startswith("refused, and"))
print(len(lines), "damaged modules:", all["refused"], "refused,", other, "of them only here,", all["translated"], "translated,", len(bad), "wrong")
if "-v" in sys.argv:
    print(all)
sys.exit(1 if bad or not lines else 0)
