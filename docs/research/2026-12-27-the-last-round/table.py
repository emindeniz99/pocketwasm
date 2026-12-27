#!/usr/bin/env python3
"""table.py TITLE=PATTERN...: before, fewer and both beside each other, from the logs of the apps of ../2026-12-27-a-second-switch-from-csharp/players.sh and events.py, one file with the lines BENCH for each start. PATTERN: where they are, with % for the state, such as "moto/%-*.txt". A number is the median of the starts, each of which has the best of several rounds. ~ says that the starts of the two states overlap."""
import glob
import math
import statistics as st
import sys

g = lambda l: math.exp(st.mean(map(math.log, l)))
def load(pattern, n):
    d = {}; starts = 0
    for f in sorted(glob.glob(pattern.replace("%", n))):
        L = [x.rstrip("\r\n").split("\t") for x in open(f)]
        assert L and L[-1][2] == "# END" and not any("FAILED" in x[2] for x in L), f
        starts += 1
        for x in L:
            if not x[2].startswith("#"): d.setdefault(x[2], []).append((float(x[3]), x[4]))
    assert starts, pattern
    return d, starts
for one in sys.argv[1:]:
    title, pattern = one.split("=")
    X = {n: load(pattern, n) for n in ("before", "fewer", "both")}
    T = {n: {p: [a for a, _ in v] for p, v in X[n][0].items()} for n in X}
    P = list(T["before"])
    for p in P: assert len({b for n in X for _, b in X[n][0][p]}) == 1, p
    m = {n: {p: st.median(T[n][p]) for p in P} for n in T}
    q = lambda a, b, p: m[a][p] / m[b][p]
    clear = lambda a, b, p: "" if min(T[a][p]) > max(T[b][p]) or max(T[a][p]) < min(T[b][p]) else " ~"
    print("\n### %s, starts %s, spread %s\n\n| | before, ms | fewer / before | both / fewer | both / before |\n|---|---:|---:|---:|---:|" % (title, {n: X[n][1] for n in X}, {n: "%.1f%%" % (100 * st.median(max(v) / min(v) - 1 for v in T[n].values())) for n in T}))
    pairs = [("fewer", "before"), ("both", "fewer"), ("both", "before")]
    for p in P: print("| %s | %.3g | %s |" % (p, m["before"][p], " | ".join("%.2f%s" % (q(a, b, p), clear(a, b, p)) for a, b in pairs)))
    G = [("C", "C "), ("events, the code is there", "event "), ("events, from the bytes on", "first "), ("scripts in QuickJS", "JS "), ("scripts in Lua", "Lua ")]
    for t, s in [(t, [p for p in P if p.startswith(k) and p != "Lua start"]) for t, k in G]:
        if s: print("| **%s, %d** | | %s |" % (t, len(s), " | ".join("**%.3f**" % g([q(a, b, p) for p in s]) for a, b in pairs)))
