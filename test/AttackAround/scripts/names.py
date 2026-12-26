#!/usr/bin/env python3
"""names.py COMP.dll OUT SEED COUNT: components with two or three imports or exports whose names are odd or nearly the same. Prints where the check here and that of wasm-tools say something else."""
import collections, os, random, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
dll, out, seed, count = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); os.makedirs(out, exist_ok=True); r = random.Random(seed)
def u(n):
    b = b""
    while True:
        x = n & 127; n >>= 7
        if n: b += bytes([x | 128])
        else: return b + bytes([x])
s = lambda t: u(len(t)) + t
sec = lambda i, b: bytes([i]) + s(b)
WORDS = ["a", "b", "ab", "a-b", "A", "A-b", "AB", "Ab", "a1", "a-1", "1a", "a--b", "-a", "a-", "", "foo", "foo-bar", "fooBar", "\u212a", "é", "a b", "a_b", "x" * 200, "r", "R", "self"]
VERS = ["", "@1.0.0", "@0.2.0", "@0.2.1", "@1.0", "@1", "@01.0.0", "@1.0.0-rc.1", "@1.0.0-rc.01", "@1.0.0+b", "@1.0.0-", "@", "@1.0.0@1.0.0", "@99999999999999999999.0.0", "@0.0.1"]
def name():
    k = r.randrange(12); w = lambda: r.choice(WORDS if r.random() < 0.35 else ["a", "b", "ab", "a-b", "A-b", "foo", "r"])
    if k < 4: return w()
    if k < 6: return "[method]" + r.choice(["r", "R", "r", w()]) + r.choice([".", ".", "", ".."]) + w()
    if k == 6: return "[static]" + r.choice(["r", "R", "r", w()]) + "." + w()
    if k == 7: return "[constructor]" + r.choice(["r", "r", "R", w()])
    if k < 11: return w() + ":" + w() + r.choice(["/", "/", ""]) + w() + r.choice(["", "/" + w()] if r.random() < 0.1 else [""]) + r.choice(VERS)
    return r.choice(["url=<https://a.b>", "locked-dep=<a:b>", "unlocked-dep=<a:b@{>=1.0.0}>", "integrity=<sha256-a>", "[implements=<a:b/c>]x", "[get]r.a", "[set]r.a", "[method]r.r", "[static]r.r", "a:b/c/d", "[]a", "[method]", "a\0"])
# Types: 0 a function of nothing; 1 an empty instance; with a resource r that is imported first: 2 own, 3 borrow, 4 a method, 5 a constructor, 6 one that gives result own
def component():
    b = b"\0asm\x0d\0\x01\0"; exporting = r.random() < 0.4
    resource = r.random() < 0.7
    if exporting:
        if resource: b += sec(7, b"\x01\x3f\x7f\x00") + sec(11, b"\x01\x00" + s(b"r") + b"\x03\x00\x00")
        own = 1
    elif resource: b += sec(10, b"\x01\x00" + s(b"r") + b"\x03\x01"); own = 0
    base = (2 if exporting else 1) if resource else 0
    types = [b"\x40\x00\x01\x00", b"\x42\x00"] + ([b"\x69" + u(own), b"\x68" + u(own), b"\x40\x01" + s(b"self") + u(base + 3) + b"\x01\x00", b"\x40\x00\x00" + u(base + 2), b"\x6a\x01" + u(base + 2) + b"\x00", b"\x40\x00\x00" + u(base + 6)] if resource else [])
    b += sec(7, u(len(types)) + b"".join(types)); all = []
    n = r.randint(1, 3); body = u(n); functions = 0
    if exporting:
        b += sec(1, b"\0asm\x01\0\0\0" + sec(1, b"\x03\x60\0\0\x60\x01\x7f\0\x60\0\x01\x7f") + sec(3, b"\x03\0\x01\x02") + sec(7, b"\x03\x01a\0\0\x01b\0\x01\x01c\0\x02") + sec(10, b"\x03\x02\0\x0b\x02\0\x0b\x04\0\x41\0\x0b")) + sec(2, b"\x01\0\0\0") + sec(6, b"\x03" + b"".join(b"\0\0\x01\0" + s(c) for c in (b"a", b"b", b"c")))
        lifts = [b"\0\0\0\0" + u(base)] + ([b"\0\0\x01\0" + u(base + 4), b"\0\0\x02\0" + u(base + 5)] if resource else []); b += sec(8, u(len(lifts)) + b"".join(lifts)) + sec(5, b"\x01\x01\0")
    for _ in range(n):
        t = name(); t = r.choice([t, t, t.upper(), t.replace("-", "")]) if r.random() < 0.2 else (r.choice(all) if all and r.random() < 0.2 else t); all.append(t)
        method, make, inside = t.startswith("[method]") or t.startswith("[get]"), t.startswith("[constructor]"), ":" in t
        lie = r.random() < 0.15
        if exporting:
            kind = (b"\x05\0" if inside != lie else b"\x01" + u(1 if method and resource else 2 if make and resource else 0))
            body += b"\0" + s(t.encode()) + kind + b"\0"
        else:
            kind = (b"\x05" + u(base + 1) if inside != lie else b"\x01" + u(base + (4 if method and resource else r.choice([5, 5, 7]) if make and resource else 0)))
            body += b"\0" + s(t.encode()) + kind
    return b + sec(11 if exporting else 10, body), all
wrote = []
for k in range(count):
    b, all = component(); f = "n%d_%05d.wasm" % (seed, k); open(os.path.join(out, f), "wb").write(b); wrote.append((f, all))
p = subprocess.run(["dotnet", dll, "check", out], capture_output=True, text=True); ours = dict(l.split("\t", 1) for l in p.stdout.split("\n") if "\t" in l)
def its(x):
    p = subprocess.run(["wasm-tools", "validate", "-f", "all", os.path.join(out, x[0])], capture_output=True, text=True); words = [l.strip() for l in p.stderr.split("\n") if l.strip()]
    return "good" if p.returncode == 0 else "bad: " + words[-1]
with ThreadPoolExecutor(4) as pool: theirs = list(pool.map(its, wrote))
kinds, good = collections.OrderedDict(), 0
for (f, all), b in zip(wrote, theirs):
    a = ours.get(f, "nothing"); good += a == "good" and b == "good"
    if (a == "good") != (b == "good"): kinds.setdefault(("here " + a + " | wasm-tools " + b)[:70], []).append((f, all, a, b))
print("%d components, %d good in both, %d differ" % (count, good, sum(map(len, kinds.values()))))
for k, x in kinds.items(): print(len(x), x[0][0], x[0][1], "| here:", x[0][2][:160], "| wasm-tools:", x[0][3][:200])
sys.exit(1 if kinds else 0)
