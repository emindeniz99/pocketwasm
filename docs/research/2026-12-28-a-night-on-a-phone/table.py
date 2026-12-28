#!/usr/bin/env python3
"""table.py FOLDER [PICTURE.svg]: reads night.tsv (the app) and host.tsv (night.sh), prints what the page says about growth and frames, and draws the night."""
import statistics as st
import sys


def rows(path):
    for line in open(path, encoding="utf-8"):
        first, *rest = line.rstrip("\n").split("\t")
        yield {"at": first, **dict(x.split("=", 1) for x in rest if "=" in x)}


def slope(points):
    x, y = [p[0] for p in points], [p[1] for p in points]
    mx, my = st.mean(x), st.mean(y)
    return 60 * sum((a - mx) * (b - my) for a, b in points) / sum((a - mx) ** 2 for a in x)


app, host = list(rows(sys.argv[1] + "/night.tsv")), list(rows(sys.argv[1] + "/host.tsv"))
lives = []
for r in host:
    if not lives or lives[-1][0]["pid"] != r["pid"]:
        lives.append([])
    lives[-1].append(r)
for n, life in enumerate(lives, 1):
    mine = [r for r in app if r["start"] == str(n)]
    print(f"life {n}: {len(life)} minutes, {len(mine)} lines of the app")
    parts = [(life, k, 1000) for k in ("pss", "swap")] + [(mine, k, 1000) for k in ("live KB", "heap KB", "Unity KB")]
    for source, key, by in parts:
        p = [(i if source is life else int(r["minute"]) + 1, float(r[key]) / by) for i, r in enumerate(source, 1) if key in r]
        hours = [[v for m, v in p if h * 60 < m <= h * 60 + 60 and m > 10] for h in range(4)]
        print(f"  {key:10} MB, median of each hour after ten minutes:", *(f"{st.median(h):.2f}" for h in hours if h), f"| least {min(v for m, v in p if m > 10):.2f}, most {max(v for m, v in p if m > 10):.2f}, a line through all of them {slope([x for x in p if x[0] > 10]):+.3f} an hour")
    for key in ("frame median", "frame 99%", "update median", "update 99%", "C# yard ms", "engine yard ms", "js ms", "js kept ms", "lua ms", "plugin ms", "save ms", "save longest ms", "longest"):
        p = [(int(r["minute"]) + 1, float(r[key])) for r in mine if key in r]
        hours = [[v for m, v in p if h * 60 < m <= h * 60 + 60 and m > 10] for h in range(4)]
        print(f"  {key:15} median of each hour:", *(f"{st.median(h):.2f}" for h in hours if h), f"| most {max(v for m, v in p if m > 1):.2f}")
print("frames counted", sum(int(r["frames"]) for r in app), "| minutes at 30 a second", sum(float(r["frame median"]) > 25 for r in app), "| heat", min(int(r["heat"]) for r in host) / 10, "to", max(int(r["heat"]) for r in host) / 10)

if len(sys.argv) > 2:
    wide, left, top, high, gap = 760, 56, 34, 110, 48
    t = {r["at"][:16]: i for i, r in enumerate(host, 1)}
    first, ends, at = [], [], 0
    for life in lives:
        first.append(at)
        at += len(life)
        ends.append(at)
    minute = lambda r: first[int(r["start"]) - 1] + int(r["minute"]) + 1
    panels = [
        ("Memory of the process, MB", 0, 250, 50, [(i, float(r["pss"]) / 1000) for i, r in enumerate(host, 1)], False),
        ("What C# still holds after a whole collection, MB", 0, 10, 2.5, [(minute(r), float(r["live KB"]) / 1024) for r in app if "live KB" in r], True),
        ("Frame, median of the minute, ms", 0, 40, 10, [(minute(r), float(r["frame median"])) for r in app], False),
    ]
    x = lambda m: left + (wide - left - 16) * m / len(host)
    o = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {wide} {top + 3 * (high + gap)}" font-family="system-ui, sans-serif" font-size="12" fill="#666666" role="img" aria-label="Seven hours: memory of the process, what C# holds, and the time of a frame">', '<rect width="100%" height="100%" fill="#ffffff"/>']
    for n, (name, low, most, step, points, dots) in enumerate(panels):
        y0 = top + n * (high + gap)
        y = lambda v: y0 + high - high * (v - low) / (most - low)
        o.append(f'<text x="{left}" y="{y0 - 12}" fill="#191919" font-weight="600">{name}</text>')
        v = low
        while v <= most:
            o.append(f'<path d="M{left} {y(v):.1f}H{wide - 16}" stroke="#e1e0d9"/><text x="{left - 8}" y="{y(v) + 4:.1f}" text-anchor="end">{v:g}</text>')
            v += step
        for e in ends[:-1]:
            o.append(f'<path d="M{x(e):.1f} {y0}V{y0 + high}" stroke="#898781" stroke-dasharray="3 3"/>')
        for a, b in zip([0] + ends[:-1], ends):
            part = [(x(m), y(v)) for m, v in points if a < m <= b]
            o.append('<path fill="none" stroke="#257de0" stroke-width="2" stroke-linejoin="round" d="M' + "L".join(f"{p:.1f} {q:.1f}" for p, q in part) + '"/>')
            if dots:
                o += [f'<circle cx="{p:.1f}" cy="{q:.1f}" r="4" fill="#257de0" stroke="#ffffff" stroke-width="2"/>' for p, q in part]
        if n == 0:
            o.append(f'<text x="{x(ends[2]) + 6:.1f}" y="{y0 + high - 6}">at each dashed line it was ended and started again</text>')
    for h in range(8):
        o.append(f'<text x="{x(h * 60):.1f}" y="{top + 3 * high + 2 * gap + 18}" text-anchor="middle">{h} h</text>')
    open(sys.argv[2], "w", encoding="utf-8").write("\n".join(o + ["</svg>"]) + "\n")
