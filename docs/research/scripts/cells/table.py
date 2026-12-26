"""table.py FOLDER DEVICE: compares the reports DEVICE-now-N.txt and DEVICE-cells-N.txt."""
import glob, re, statistics as st, sys
O, dev = sys.argv[1:3]; med = st.median; T = {k: [open(f).read() for f in sorted(glob.glob(f"{O}/{dev}-{k}-[0-9].txt"))] for k in ("now", "cells")}
def speed(t): return {m[1] or m[4]: (float(m[2] or m[5]), m[3] or m[6]) for m in re.finditer(r"(?m)^(loop of 1,000,000|fib\(22\)): ([\d.]+) ms, result (\S+)|^((?:C|JS|QuickJS) [^\t\n|]+)\t([\d.]+)\t(\S+)", t)}
S = {k: [speed(t) for t in v] for k, v in T.items()}; print({k: len(v) for k, v in T.items()}, "results the same:", len({tuple((n, x[1]) for n, x in s.items()) for v in S.values() for s in v}) == 1)
g = []
for n in S["now"][0]:
    a, b = (med(s[n][0] for s in S[k]) for k in ("now", "cells")); g.append(b / a); spread = max((max(s[n][0] for s in S[k]) / min(s[n][0] for s in S[k]) - 1) * 100 for k in S); print(f"| {n} | {a:.1f} | {b:.1f} | {100 * (b / a - 1):+.0f} % | spread {spread:.1f} %")
print(f"geometric mean {100 * (st.geometric_mean(g) - 1):+.1f} %")
def rows(t): return {l.split("|")[1].strip(): [float(x) for x in l.split("|")[2:-1]] for l in t.split("\n") if l.startswith("| ") and "---" not in l and "| ms" not in l}
names = "first of all;checked;file;reading and checking;translating;known;with ready code;reading the code;taking it;KB;functions".split(";")
for w in rows(T["now"][0]):
    print("==", w)
    for i, n in enumerate(names): print(f"  {n:22}" + "  ".join(f"{k} {med(rows(t)[w][i] for t in T[k]):8.2f}" for k in T))
for k in T: print(k, *[sorted(float(x) for t in T[k] for x in re.findall(p + r".*?middle ([\d.]+)", t)) for p in ("quickjs-alone", "hunt.wasm")])
