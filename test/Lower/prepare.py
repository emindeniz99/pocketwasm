#!/usr/bin/env python3
"""prepare.py LOWER FROM TO [FILE...]: the official tests of the folder FROM with each module through the program LOWER, in the folder TO. What a module needs is gone then. Modules that the tool does not take stand as "needs" with its reason, so that the test program counts them as left out. Those that are not valid, and those about the text format, are left out here."""
import collections, os, re, subprocess, sys

lower, source, to = sys.argv[1:4]
names = sys.argv[4:] or sorted(n[:-4] for n in os.listdir(source) if n.endswith(".txt"))
why = collections.Counter()
features = "--features=mvp,mutable-global,sign-extension,saturating-float-to-int,multi-value,bulk-memory,reference-types,extended-const"
wrong = 0
for name in names:
    folder = os.path.join(to, name)
    os.makedirs(folder, exist_ok=True)
    out = []
    for line in open(os.path.join(source, name + ".txt")).read().split("\n"):
        f = line.split("\t")
        if f[0] == "texts" or f[0] == "refuse" and f[3] in ("invalid", "malformed"):
            continue
        if f[0] in ("module", "define", "refuse"):
            made = os.path.join(folder, f[2])
            r = subprocess.run([lower, os.path.join(source, name, f[2]), made], capture_output=True, text=True)
            if r.returncode:
                reason = "lower: " + (re.sub(r" \(at offset.*| \{.*?\}", "", r.stderr.strip().split("\n")[0]).replace("lower: ", "") if r.returncode == 1 else "it ends with " + str(r.returncode) + " " + r.stderr[:300].replace("\n", " "))
                why[reason] += 1
                if f[0] == "refuse":
                    continue
                f[4] = reason.replace(",", "")
            else:
                v = subprocess.run(["wasm-tools", "validate", features, made], capture_output=True, text=True)
                if v.returncode:
                    wrong += 1
                    print("NOT VALID", name, f[1], f[2], v.stderr.strip().replace("\n", " ")[:300])
                if f[0] != "refuse":
                    f[4] = ""
        out.append("\t".join(f))
    open(os.path.join(to, name + ".txt"), "w").write("\n".join(out))
for reason, n in why.most_common():
    print(n, reason)
print(len(names), "files,", wrong, "modules not valid")
sys.exit(wrong > 0)
