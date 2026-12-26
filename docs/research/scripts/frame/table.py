"""table.py FILES...: each number of the rounds, the middle of the middles and the longest of all"""
import re, statistics, sys
rows, order = {}, []
for f in sys.argv[1:]:
    for l in open(f):
        l = l.strip().removeprefix("PRO "); p = [x.strip() for x in l.split(" | ")]
        if len(p) > 1:
            if p[0] not in rows: rows[p[0]] = {}; order.append(p[0])
            for x in p[1:]:
                m = re.match(r"(middle|longest|first|once|best|95 of 100) (\S+)$", x)
                if m: rows[p[0]].setdefault(m[1], []).append(float(m[2]))
                elif "longer than" in x: rows[p[0]].setdefault("late", []).append(float(re.search(r"ms: (\d+)", x)[1]))
        else:
            m = re.match(r"(.*?)(longest(?: pause)?) ([\d.]+) ms", l)
            if m:
                k = m[1] + "PAUSE"
                if k not in rows: rows[k] = {}; order.append(k)
                rows[k].setdefault("longest", []).append(float(m[3]))
for k in order: print(k, "|", ", ".join(f"{n} {(max if n in ('longest','late') else statistics.median)(v):g}" + (f" ({min(v):g} to {max(v):g})" if n in ("middle", "once") and max(v) > 1.08 * min(v) else "") for n, v in rows[k].items()))
