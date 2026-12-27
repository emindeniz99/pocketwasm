"""table3.py FOLDER BASE NEW...: medians over all starts and orders of raw files CORE-NAME[-oN]-START.txt; each NEW against BASE."""
import glob, re, statistics as st, sys
O, base, new = sys.argv[1], sys.argv[2], sys.argv[3:]; med = st.median
for core in ("large", "small"):
    D = {k: [{l.split("\t")[0]: l.rstrip("\n").split("\t")[1:] for l in open(f)} for f in sorted(glob.glob(f"{O}/{core}-*.txt")) if re.fullmatch(rf".*/{core}-{re.escape(k)}(-o\d)?-\d+\.txt", f)] for k in (base, *new)}
    if not D[base]: continue
    print(f"\n## {core}: starts {[len(v) for v in D.values()]}, results the same: {len({tuple((n, v[1]) for n, v in d.items()) for k in D for d in D[k]}) == 1}")
    q = lambda k, n, f: med(f([float(x) if x != "NaN" else 0 for x in d[n]]) for d in D[k]); F = (lambda v: v[0], lambda v: v[2], lambda v: v[3], lambda v: v[2] / v[3]); G = {k: [[], [], []] for k in new}
    print("| | ms " + base + " | " + " | ".join(f"{k}: ms, time, instructions, cycles" for k in new) + " | IPC " + " / ".join(D) + " |")
    for n in D[base][0]:
        b = [q(base, n, f) for f in F]; row = f"| {n} | {b[0]:.2f} |"; ipc = [b[3]]
        for k in new:
            a = [q(k, n, f) for f in F]; r = [a[i] / b[i] for i in range(3)]; [G[k][i].append(r[i]) for i in range(3)]; ipc.append(a[3]); row += f" {a[0]:.2f}, " + ", ".join(f"{100*x-100:+.0f}" for x in r) + " % |"
        print(row + " " + " / ".join(f"{x:.1f}" for x in ipc) + " |")
    for k in new: print(f"geometric mean {k}: time %+.1f, instructions %+.1f, cycles %+.1f %%" % tuple(100 * st.geometric_mean(x) - 100 for x in G[k]))
