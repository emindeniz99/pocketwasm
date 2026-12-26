"""table.py FOLDER: compares CORE-now-N.txt and CORE-cells-N.txt of run.sh: ms, result, instructions, cycles, cycles on the large cores of the best round."""
import glob, statistics as st, sys
O = sys.argv[1]; med = st.median; geo = st.geometric_mean; R = {}
for core in ("large", "small"):
    D = {k: [{l.split("\t")[0]: l.rstrip("\n").split("\t")[1:] for l in open(f)} for f in sorted(glob.glob(f"{O}/{core}-{k}-*.txt"))] for k in ("now", "cells")}
    same = len({tuple((n, v[1]) for n, v in d.items()) for k in D for d in D[k]}) == 1; print(f"\n## {core}: {[len(D[k]) for k in D]} starts, results the same: {same}")
    print("| | ms now | cells | | instructions | cycles | IPC now | cells | GHz now | cells | spread ms now | cells | large share |")
    ratios = [[], [], []]
    for n in D["now"][0]:
        q = lambda k, f: med(f([float(x) if x != "NaN" else 0 for x in d[n]]) for d in D[k]); T, I, C, L = (lambda v: v[0]), (lambda v: v[2]), (lambda v: v[3]), (lambda v: v[4] / v[3])
        r = [q("cells", f) / q("now", f) for f in (T, I, C)]; [a.append(b) for a, b in zip(ratios, r)]; sp = {k: (max(float(d[n][0]) for d in D[k]) / min(float(d[n][0]) for d in D[k]) - 1) * 100 for k in D}
        ipc = lambda k: q(k, lambda v: v[2] / v[3]); ghz = lambda k: q(k, lambda v: v[3] / v[0] / 1e6)
        print(f"| {n} | {q('now', T):.2f} | {q('cells', T):.2f} | {100*r[0]-100:+.0f} % | {100*r[1]-100:+.0f} % | {100*r[2]-100:+.0f} % | {ipc('now'):.2f} | {ipc('cells'):.2f} | {ghz('now'):.2f} | {ghz('cells'):.2f} | {sp['now']:.0f} | {sp['cells']:.0f} | {q('now', L):.2f} |")
    print("geometric mean: time %+.1f %%, instructions %+.1f %%, cycles %+.1f %%" % tuple(100 * geo(x) - 100 for x in ratios))
