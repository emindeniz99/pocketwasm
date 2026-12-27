# table.py FIRST=FILE,FILE.. NAME=FILE,..: the lines of Bench.cs from several starts of each engine. A cell is the median of the starts, each of which is the best of several rounds. In brackets: how many times as long as the first column.
import math, re, statistics, sys

names, rows, results = [], {}, {}
for one in sys.argv[1:]:
    name, files = one.split("=")
    names.append(name)
    for file in files.split(","):
        lines = [x.rstrip("\r\n").split("\t") for x in open(file)]
        assert lines[-1][2] == "# END" and not any("FAILED" in x[2] for x in lines), file
        for x in lines:
            if x[2].startswith("#"):
                continue
            rows.setdefault(x[2], {}).setdefault(name, []).append(float(x[3]))
            if results.setdefault(x[2], x[4]) != x[4]:
                print("DIFFERENT RESULTS", x[2], name, x[4], results[x[2]])
print("| ms | " + " | ".join(names) + " |\n|---|" + "---:|" * len(names))
groups = {"all 20": lambda n: True, "all but C sort and the start": lambda n: n not in ("C sort", "QuickJS starts"), "C": lambda n: n.startswith("C "), "scripts": lambda n: n.startswith("JS ")}
ratios = {}
spread = {}
for what, by in rows.items():
    middle = {n: statistics.median(by[n]) for n in names}
    for n in names:
        ratios.setdefault(n, {})[what] = middle[n] / middle[names[0]]
        spread.setdefault(n, []).append(max(by[n]) / min(by[n]) - 1)
    print("| %s | %s |" % (what, " | ".join("%.3g" % middle[n] + (" (%.2f)" % ratios[n][what] if n != names[0] else "") for n in names)))
for group, has in groups.items():
    print("| **%s, mean of the ratios** | " % group + " | ".join("**%.2f**" % math.exp(statistics.mean(math.log(r) for w, r in ratios[n].items() if has(w))) for n in names) + " |")
print("starts: " + ", ".join("%s %d" % (n, max(len(v[n]) for v in rows.values())) for n in names) + "; between the fastest and the slowest start of an engine: " + ", ".join("%s %.0f %%" % (n, 100 * statistics.median(spread[n])) for n in names), file=sys.stderr)
