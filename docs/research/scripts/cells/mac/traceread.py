"""traceread.py TRACE...: the ratios of 'CPU Counters', weighted by cycles, only on the core with most samples of its kind."""
import subprocess, sys, xml.etree.ElementTree as ET, collections
for f in sys.argv[1:]:
    x = subprocess.run(["xcrun", "xctrace", "export", "--input", f, "--xpath", '/trace-toc/run[@number="1"]/data/table[@schema="MetricTable"]'], capture_output=True, text=True).stdout
    root = ET.fromstring(x); ids = {e.get("id"): e for e in root.iter() if e.get("id")}; get = lambda e: ids[e.get("ref")] if e.get("ref") else e
    rows = collections.defaultdict(dict); cores = {}
    for r in root.iter("row"):
        c = [get(e) for e in r]; key = (c[0].text, c[7].get("fmt")); rows[key][c[2].text] = (float(c[6].text), c[8].text)
    kinds = collections.Counter(k[1].split("(")[1].rstrip(")") for k in rows); S = collections.defaultdict(float); n = 0
    for (t, core), m in rows.items():
        cyc = m.get("cycle", (0, ""))[0]
        if not cyc: continue
        n += cyc
        for name, (v, ratio) in m.items(): S[name] += v * (cyc if ratio == "1" else 1)
    print(f.split("/")[-1], dict(kinds), " ".join(f"{k} {v / n:.4g}" for k, v in sorted(S.items()) if k != "cycle"))
