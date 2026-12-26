#!/usr/bin/env python3
"""values.py OUT SEED COUNT: components that pass values to each other and lie about them. In each, one component calls a function of another with random numbers for its registers and random bytes in its memory; the memory that the
other one gives comes from a realloc that may lie too. The result is a sum over all that arrived and over what realloc was asked for. Prints OUT/NAME.wasm names; compare.py beside this one runs them here and in wasmtime."""
import random, subprocess, sys, os
from concurrent.futures import ThreadPoolExecutor

out, seed, count = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
os.makedirs(out, exist_ok=True)

SIMPLE = ["bool", "s8", "u8", "s16", "u16", "s32", "u32", "s64", "u64", "f32", "f64", "char", "string"]
FLAT = {"bool": "i", "s8": "i", "u8": "i", "s16": "i", "u16": "i", "s32": "i", "u32": "i", "s64": "l", "u64": "l", "f32": "f", "f64": "d", "char": "i", "string": "ii"}
WASM = {"i": "i32", "l": "i64", "f": "f32", "d": "f64"}

def join(a, b):
    r = ""
    for i in range(max(len(a), len(b))):
        if i >= len(a): r += b[i]
        elif i >= len(b) or a[i] == b[i]: r += a[i]
        else: r += "i" if a[i] + b[i] in ("if", "fi") else "l"
    return r

class Types:
    def __init__(self, r): self.r, self.defs, self.n = r, [], 0
    def name(self, text):
        self.n += 1; k = self.n
        # Flags, enums and variants need a name for others.
        self.defs.append("(type $u%d %s) (export $t%d \"t%d\" (type $u%d))" % (k, text, k, k, k) if text[1:4] in ("fla", "enu", "var") else "(type $t%d %s)" % (k, text)); return "$t%d" % k
    # Gives how it is written, and its registers.
    def make(self, deep):
        r = self.r; k = r.randrange(11) if deep > 0 else 0
        if k <= 2: one = r.choice(SIMPLE + ["string", "string"]); return one, FLAT[one]
        if k <= 4: return self.name("(list %s)" % self.make(deep - 1)[0]), "ii"
        if k == 5: all = [self.make(deep - 1) for _ in range(r.randint(1, 4))]; return self.name("(tuple %s)" % " ".join(a for a, _ in all)), "".join(f for _, f in all)
        if k == 6: a, f = self.make(deep - 1); return self.name("(option %s)" % a), "i" + f
        if k == 7: (a, f), (b, g) = self.make(deep - 1), self.make(deep - 1); return self.name("(result %s (error %s))" % (a, b)), "i" + join(f, g)
        if k == 8: all = [self.make(deep - 1) for _ in range(r.randint(1, 4))]; f = ""; [f := join(f, g) for _, g in all]; return self.name("(variant %s)" % " ".join('(case "c%d" %s)' % (i, a) for i, (a, _) in enumerate(all))), "i" + f
        if k == 9: return self.name("(flags %s)" % " ".join('"f%d"' % i for i in range(r.choice([1, 3, 8, 9, 16, 17, 32])))), "i"
        return self.name("(enum %s)" % " ".join('"e%d"' % i for i in range(r.choice([1, 2, 255, 256, 257, 300])))), "i"

def number(r, kind, pages):
    size = pages << 16
    if kind == "i": return "(i32.const %d)" % r.choice([0, 1, 2, 3, 4, 5, 7, 8, 16, 24, 64, 128, 256, 1024, 2048, 4096, 8192, r.randrange(size) & -8, size - 8, size - 4, size, size + 4, 0x7FFFFFFF, -1, -2147483648, 0xD800, 0x10FFFF, 0x110000, r.randrange(256), r.getrandbits(32) - (1 << 31)] if r.random() < 0.12 else [0, 0, 0, 1, 1, 8, 16, 64, 1024, 2048, 4096])
    if kind == "l": return "(i64.const %d)" % r.choice([0, 1, -1, 1 << 62, r.getrandbits(63), 65, 4096])
    return "(%s.const %s)" % (WASM[kind], r.choice(["0", "-0", "1.5", "inf", "-inf", "1e-40"]))

def memory(r):
    # Small numbers and letters, so that a part of it is lists and texts that hold.
    b = bytearray()
    while len(b) < 8192:
        k = r.choice([0] * 10 + list(range(5, 12)))
        if k < 5: b += r.choice([0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 3, 8, 16, 64, 1024, 4096]).to_bytes(4, "little")
        elif k < 8: b += r.choice(["abcd", "é€a", "😀", "żółw", "\0\0\0\0", "ÿþ"]).encode("utf-8")
        elif k == 8: b += r.choice(["ab", "é€", "😀", "ż"]).encode("utf-16-le")
        elif k == 9: b += (r.choice([1, 2, 4, 8]) | 1 << 31).to_bytes(4, "little")
        elif k == 10: b += r.randbytes(4) if r.random() < 0.1 else b"\0\0\0\0"
        else: b += (0xD83D).to_bytes(2, "little") + r.choice([b"a\0", b"\0\xDE"])
        while len(b) % 4: b += b"\0"
    return "".join("\\%02x" % x for x in b[:8192])

def one(k):
    r = random.Random(seed * 100003 + k); t = Types(r)
    params = [t.make(3) for _ in range(r.choice([1, 1, 2, 3]))]; result = t.make(3) if r.random() < 0.6 else None
    named = [p for p in params]; flat = "".join(f for _, f in params); gives = result[1] if result else ""
    enc = ["string-encoding=utf8", "string-encoding=utf16", "string-encoding=latin1+utf16"]; ours, its = r.choice(enc), r.choice(enc)
    pages = r.choice([1, 2])
    low = flat if len(flat) <= 16 else "i"; lowered = low + ("i" if len(gives) > 1 else ""); back = gives if len(gives) <= 1 else ""
    liftBack = gives if len(gives) <= 1 else "i"
    # What the realloc of each side does: most are right, some lie.
    def realloc(at):
        lie = r.choice(["right"] * 30 + ["odd", "end", "past", "same", "grow", "trap", "huge"])
        body = {"right": "(local.get 4)", "odd": "(i32.add (local.get 4) (i32.const 1))", "end": "(i32.sub (i32.shl (memory.size) (i32.const 16)) (local.get 3))", "past": "(i32.sub (i32.shl (memory.size) (i32.const 16)) (i32.shr_u (local.get 3) (i32.const 1)))",
                "same": "(i32.const 16384)", "grow": "(drop (memory.grow (i32.const 1))) (local.get 4)", "trap": "(if (i32.gt_u (global.get $asked) (i32.const 2)) (then (unreachable))) (local.get 4)", "huge": "(i32.const -8)"}[lie]
        # The sum has each question, and the old bytes move as realloc should. The old place is cleared: what a component writes there on the way is nobody's business.
        return lie, '''(global $asked (mut i32) (i32.const 0)) (global $sum (export "sum") (mut i32) (i32.const 0)) (global $at (mut i32) (i32.const %d))
      (func $mix (export "mix") (param i32) (global.set $sum (i32.add (i32.mul (global.get $sum) (i32.const 31)) (local.get 0))))
      (func (export "r") (param i32 i32 i32 i32) (result i32) (local i32)
        (global.set $asked (i32.add (global.get $asked) (i32.const 1)))
        (call $mix (local.get 0)) (call $mix (local.get 1)) (call $mix (local.get 2)) (call $mix (local.get 3))
        (global.set $at (i32.and (i32.add (global.get $at) (i32.const 7)) (i32.const -8))) (local.set 4 (global.get $at)) (global.set $at (i32.add (global.get $at) (local.get 3)))
        (if (i32.gt_u (global.get $at) (i32.shl (memory.size) (i32.const 16))) (then (drop (memory.grow (i32.shr_u (i32.add (local.get 3) (i32.const 131071)) (i32.const 16))))))
        (if (local.get 0) (then (memory.copy (local.get 4) (local.get 0) (select (local.get 1) (local.get 3) (i32.lt_u (local.get 1) (local.get 3)))) (memory.fill (local.get 0) (i32.const 0) (local.get 1))))
        %s)''' % (at, body)
    lieA, reA = realloc(20480); lieB, reB = realloc(20480)
    ps = "".join(" " + WASM[c] for c in (flat if len(flat) <= 16 else "i"))
    mixes = "".join("(call $mix %s) " % {"i": "(local.get %d)", "l": "(i32.wrap_i64 (i64.xor (local.get %d) (i64.shr_u (local.get %d) (i64.const 32))))", "f": "(i32.reinterpret_f32 (local.get %d))", "d": "(i32.wrap_i64 (i64.shr_u (i64.reinterpret_f64 (local.get %d)) (i64.const 32)))"}[c].replace("%d", str(i)) for i, c in enumerate(flat if len(flat) <= 16 else "i"))
    see = "(local $i i32) "; hashes = '(local.set $i (i32.const 0)) (loop $l (call $mix (i32.load (local.get $i))) (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 4))) (i32.const 65536))))'
    def defs(): return " ".join(t.defs)
    sig = " ".join('(param "p%d" %s)' % (i, a) for i, (a, _) in enumerate(params)) + (" (result %s)" % result[0] if result else "")
    # Records of types with names are not used, so the types need no export; enums, flags and variants do.
    exports, imports, seen = [], [], {}
    post = r.random() < 0.3
    resultNumbers = "".join(number(r, c, pages) for c in liftBack)
    args = "".join(number(r, c, pages) for c in lowered[:len(low)]) + ("(i32.const %d)" % r.choice([12288, 12288, 12288, 12296, 12289, (pages << 16) - 4, -8]) if len(gives) > 1 else "")
    text = '''(component
  (component $B
    %(defs)s
    (core module $Mem (memory (export "m") %(pages)d) (data (i32.const 0) "%(dataB)s")
      %(reB)s)
    (core instance $mem (instantiate $Mem)) (alias core export $mem "m" (core memory $m)) (alias core export $mem "r" (core func $r))
    (core module $M (import "" "m" (memory 1)) (import "" "mix" (func $mix (param i32))) (import "" "sum" (global $sum (mut i32)))
      (func (export "f") (param%(ps)s)%(rs)s %(see)s %(mixes)s %(hashes)s %(give)s)
      (func (export "post")%(pp)s (call $mix (i32.const 99)))
      (func (export "sum") (result i32) (global.get $sum)))
    (core instance $i (instantiate $M (with "" (instance $mem))))
    (func $f %(sig)s (canon lift (core func $i "f") (memory $m) (realloc $r) %(its)s%(post)s))
    (func $s (result u32) (canon lift (core func $i "sum")))
    (export "f" (func $f)) (export "s" (func $s)))
''' % dict(defs=defs(), pages=pages, dataB=memory(r), reB=reB, ps=ps, rs=" (result %s)" % WASM[liftBack] if liftBack else "", see=see, mixes=mixes, hashes=hashes, give=resultNumbers, pp=" (param %s)" % WASM[liftBack] if liftBack else "", sig=sig, its=its, post=' (post-return (core func $i "post"))' if post else "")
    return k, t, text, dict(args=args, pages=pages, ours=ours, reA=reA, lowered=lowered, back=back, hashes=hashes, see=see, lies=(lieA, lieB), sig=sig, r=r, params=params, result=result)

def whole(k):
    k, t, text, d = one(k); r = d["r"]
    ps = "".join(" " + WASM[c] for c in d["lowered"])
    drop = {"": "", "i": "(call $mix)", "l": "(call $mix (i32.wrap_i64))", "f": "(call $mix (i32.reinterpret_f32))", "d": "(call $mix (i32.wrap_i64 (i64.shr_u (i64.reinterpret_f64) (i64.const 32))))"}[d["back"]]
    text += '''  (instance $b (instantiate $B)) (alias export $b "f" (func $f)) (alias export $b "s" (func $s)) (core func $bs (canon lower (func $s)))
    (core module $MemA (memory (export "m") %(pages)d) (data (i32.const 0) "%(data)s")
      %(reA)s)
    (core instance $memA (instantiate $MemA)) (alias core export $memA "m" (core memory $ma)) (alias core export $memA "r" (core func $ra))
    (core func $low (canon lower (func $f) (memory $ma) (realloc $ra) %(ours)s))
    (core module $A (import "" "m" (memory 1)) (import "" "mix" (func $mix (param i32))) (import "" "sum" (global $sum (mut i32))) (import "f" "low" (func $low (param%(ps)s)%(rs)s)) (import "b" "sum" (func $b (result i32)))
      (func (export "go") (result i32) %(see)s (call $low %(args)s) %(drop)s %(hashes)s (i32.add (global.get $sum) (i32.mul (call $b) (i32.const 7)))))
    (core instance $a (instantiate $A (with "" (instance $memA)) (with "f" (instance (export "low" (func $low)))) (with "b" (instance (export "sum" (func $bs))))))
    (func (export "go") (result u32) (canon lift (core func $a "go"))))
''' % dict(pages=d["pages"], data=memory(r), reA=d["reA"], ours=d["ours"], ps=ps, rs=" (result %s)" % WASM[d["back"]] if d["back"] else "", see=d["see"], args=d["args"], drop=drop, hashes=d["hashes"])
    path = os.path.join(out, "v%d_%d" % (seed, k)); open(path + ".wat", "w").write(";; %s %s realloc of the caller: %s, of the other: %s\n" % (d["sig"], d["ours"], *d["lies"]) + text)
    p = subprocess.run(["wasm-tools", "parse", path + ".wat", "-o", path + ".wasm"], capture_output=True, text=True)
    return None if p.returncode == 0 else path + ": " + p.stderr[:600]

with ThreadPoolExecutor(4) as pool: bad = [x for x in pool.map(whole, range(count)) if x]
print("%d components, %d of them no text that wasm-tools reads" % (count, len(bad)))
for b in bad[:3]: print(b)
