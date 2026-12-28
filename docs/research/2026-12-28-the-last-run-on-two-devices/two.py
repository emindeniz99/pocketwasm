#!/usr/bin/env python3
"""two.py PATTERN PATTERN: the core before and now, on two devices, from the logs of ../2026-12-27-a-second-switch-from-csharp/players.sh, one file with the lines BENCH for each start and % for the state. A number is the median of the starts. ~: the starts of the two overlap."""
import glob, math, statistics as st, sys

def load(pattern, name):
    d, n = {}, 0
    for f in sorted(glob.glob(pattern.replace("%", name))):
        lines = [x.rstrip("\r\n").split("\t") for x in open(f)]
        assert lines[-1][2] == "# END" and not any("FAILED" in x[2] for x in lines), f
        n += 1
        for x in lines:
            if not x[2].startswith("#"): d.setdefault(x[2], []).append((float(x[3]), x[4]))
    return d, n
all = []
for pattern in sys.argv[1:]:
    a, n = load(pattern, "before"); b, m = load(pattern, "now"); print(pattern, n, m, "starts")
    for p in a: assert len({r for _, r in a[p] + b[p]}) == 1, p
    all.append({p: ([t for t, _ in a[p]], [t for t, _ in b[p]]) for p in a})
print("| | " + " | ".join(["before, ms", "now, ms", "now / before"] * len(all)) + " |\n|---|" + "---:|" * 3 * len(all))
for p in all[0]:
    row = []
    for d in all:
        x, y = d[p]; q = st.median(y) / st.median(x); clear = min(y) > max(x) or max(y) < min(x)
        row += ["%.3g" % st.median(x), "%.3g" % st.median(y), "%.2f%s" % (q, "" if clear else " ~")]
    print("| %s | %s |" % (p, " | ".join(row)))
g = lambda l: math.exp(st.mean(map(math.log, l)))
for name, has in (("C", lambda p: p.startswith("C ")), ("QuickJS", lambda p: p.startswith("JS ")), ("events", lambda p: p.startswith("event ")), ("events, first", lambda p: p.startswith("first ")), ("Lua", lambda p: p.startswith("Lua ") and p != "Lua start")):
    P = [p for p in all[0] if has(p)]
    if P: print(name, len(P), ["%.2f" % g([st.median(d[p][1]) / st.median(d[p][0]) for p in P]) for d in all])
P = [p[6:] for p in all[0] if p.startswith("event ")]
if P: print("second start as a part of the first, now", ["%.2f" % g([st.median(d["event " + p][1]) / st.median(d["first " + p][1]) for p in P]) for d in all])
