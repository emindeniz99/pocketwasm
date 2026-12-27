"""table.py FOLDER APP...: the engine as 64-bit and as 32-bit code, with (both) and without (once) the second switch, from the files FOLDER/APP-64-both-1.txt and so on. Medians of the starts; ~ stands where the starts of the two overlap. Then the geometric means over C, events and scripts. It prints DIFFERENT for a program that gave different results."""
import glob, math, statistics as st, sys

STATES = ["64-both", "64-once", "32-both", "32-once"]
PAIRS = [("32-both", "64-both"), ("32-once", "64-once"), ("64-both", "64-once"), ("32-both", "32-once")]
GROUPS = [("C", "C "), ("events, the code is there", "event "), ("events, from the bytes on", "first "), ("scripts in QuickJS", "JS "), ("scripts in Lua", "Lua ")]


def load(folder, app, state):
    times, results = {}, {}
    files = sorted(glob.glob("%s/%s-%s-*.txt" % (folder, app, state)))
    assert files, (app, state)
    for f in files:
        lines = [x.rstrip("\r\n").split("\t") for x in open(f)]
        assert lines and lines[-1][2] == "# END" and not any("FAILED" in x[2] for x in lines), f
        for x in lines:
            if not x[2].startswith("#"):
                times.setdefault(x[2], []).append(float(x[3]))
                results.setdefault(x[2], set()).add(x[4])
    return times, results, len(files)


folder, apps = sys.argv[1], sys.argv[2:]
for app in apps:
    X = {s: load(folder, app, s) for s in STATES}
    T = {s: X[s][0] for s in STATES}
    programs = list(T["64-both"])
    for p in programs:
        seen = {s: X[s][1][p] for s in STATES}
        if len(set.union(*seen.values())) != 1:
            print("DIFFERENT", p, seen)
    m = {s: {p: st.median(T[s][p]) for p in programs} for s in STATES}
    ratio = lambda a, b, p: m[a][p] / m[b][p]
    clear = lambda a, b, p: "" if min(T[a][p]) > max(T[b][p]) or max(T[a][p]) < min(T[b][p]) else " ~"
    spread = {s: "%.1f%%" % (100 * st.median(max(v) / min(v) - 1 for v in T[s].values())) for s in STATES}
    print("\n### %s, starts %s, spread %s\n" % (app, {s: X[s][2] for s in STATES}, spread))
    print("| | ARM64, ms | ARMv7, ms | ARMv7 / ARM64 | the same without the second switch | second switch on ARM64 | second switch on ARMv7 |\n|---|---:|---:|---:|---:|---:|---:|")
    for p in programs:
        print("| %s | %.3g | %.3g | %s |" % (p, m["64-both"][p], m["32-both"][p], " | ".join("%.2f%s" % (ratio(a, b, p), clear(a, b, p)) for a, b in PAIRS)))
    for title, start in GROUPS:
        some = [p for p in programs if p.startswith(start) and p != "Lua start"]
        if some:
            print("| **%s, %d** | | | %s |" % (title, len(some), " | ".join("**%.3f**" % math.exp(st.mean(math.log(ratio(a, b, p)) for p in some)) for a, b in PAIRS)))
    print("| **all %d** | | | %s |" % (len(programs), " | ".join("**%.3f**" % math.exp(st.mean(math.log(ratio(a, b, p)) for p in programs)) for a, b in PAIRS)))
