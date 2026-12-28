#!/usr/bin/env python3
"""gen.py SEED FOLDER: writes one random function as five modules that must give the same result: plain, with 5,000 variables before its own, with 4,200 operands below its own, with both, and with jumps over 33,000 cells. The compiler takes another way for each."""
import random, sys

EDGE = [0, 1, -1, 2, 7, 255, 32767, 32768, -32768, -32769, 65535, 65536, 0x7FFFFFFF, -0x80000000, 0x12345678]

class Gen:
    def __init__(self, seed, junk):
        self.r = random.Random(seed)
        self.junk = junk
        self.big = 0
        self.labels = []   # (name, kind, type or None)
        self.n = 0
        self.loops = 0

    def name(self):
        self.n += 1
        return "$L%d" % self.n

    def pad(self):
        k = self.r.choice([0, 0, 0, 30, 33000])
        if not self.junk:
            return ""
        if k > 100:
            if self.big >= 3:
                k = 30
            else:
                self.big += 1
        return "".join("(local.set $junk (i32.const %d))\n" % (i & 1023) for i in range(k))

    def c32(self):
        r = self.r
        return r.choice(EDGE) if r.random() < 0.6 else r.randint(-70000, 70000)

    def e32(self, d):
        r = self.r
        if d <= 0 or r.random() < 0.15:
            k = r.randrange(4)
            if k == 0: return "(i32.const %d)" % self.c32()
            if k == 1: return "(global.get $g0)"
            return "(local.get %s)" % r.choice(["$a", "$b", "$i0", "$i1", "$i2", "$i3"])
        k = r.randrange(20)
        if k < 5:
            op = r.choice(["add", "sub", "mul", "and", "or", "xor", "shl", "shr_s", "shr_u", "rotl"])
            b = "(i32.const %d)" % self.c32() if r.random() < 0.5 else self.e32(d - 1)
            return "(i32.%s %s %s)" % (op, self.e32(d - 1), b)
        if k < 8:
            op = r.choice(["eq", "ne", "lt_s", "lt_u", "gt_s", "gt_u", "le_s", "le_u", "ge_s", "ge_u"])
            b = "(i32.const %d)" % self.c32() if r.random() < 0.5 else self.e32(d - 1)
            a = self.e32(d - 1)
            return "(i32.%s %s %s)" % ((op, a, b) if r.random() < 0.8 else (op, b, a))
        if k == 8:
            op = r.choice(["eq", "ne", "lt_s", "lt_u", "gt_s", "gt_u", "le_s", "le_u", "ge_s", "ge_u"])
            return "(i64.%s %s %s)" % (op, self.e64(d - 1), self.e64(d - 1))
        if k == 9: return "(i32.eqz %s)" % self.e32(d - 1)
        if k == 10: return "(i64.eqz %s)" % self.e64(d - 1)
        if k == 11: return "(i32.wrap_i64 %s)" % self.e64(d - 1)
        if k == 12: return "(select %s %s %s)" % (self.e32(d - 1), self.e32(d - 1), self.e32(d - 1))
        if k == 13: return "(local.tee %s %s)" % (r.choice(["$i0", "$i1", "$i2", "$i3"]), self.e32(d - 1))
        if k == 14:
            op = r.choice(["i32.load", "i32.load8_u", "i32.load8_s", "i32.load16_u", "i32.load16_s"])
            return "(%s offset=%d %s)" % (op, r.choice([0, 0, 4, 100]), self.addr(d))
        if k == 15: return "(if (result i32) %s (then %s %s) (else %s %s))" % (self.e32(d - 1), self.pad(), self.e32(d - 1), self.pad(), self.e32(d - 1))
        if k == 16:
            l = self.name()
            return "(block %s (result i32) (drop (br_if %s %s %s)) %s)" % (l, l, self.e32(d - 1), self.e32(d - 1), self.e32(d - 1))
        if k == 17: return "(call $h1 %s %s)" % (self.e32(d - 1), self.e32(d - 1))
        if k == 18: return "(i32.div_u %s (i32.or %s (i32.const 1)))" % (self.e32(d - 1), self.e32(d - 1))
        return "(i32.add (i32.shl %s (i32.const %d)) %s)" % (self.e32(d - 1), r.choice([1, 2, 3]), self.e32(d - 1))

    def addr(self, d):
        r = self.r
        k = r.randrange(4)
        inner = "(i32.and %s (i32.const 0xff8))" % self.e32(d - 1)
        if k == 0: return inner
        if k == 1: return "(i32.add %s (i32.const %d))" % (inner, r.choice([8, 16, 1024]))
        if k == 2: return "(i32.shl (i32.and %s (i32.const 0x3ff)) (i32.const 2))" % self.e32(d - 1)
        return "(i32.add (local.get $base) (i32.shl (i32.and %s (i32.const 0xff)) (i32.const %d)))" % (self.e32(d - 1), r.choice([1, 2, 3]))

    def e64(self, d):
        r = self.r
        if d <= 0 or r.random() < 0.15:
            k = r.randrange(4)
            if k == 0: return "(i64.const %d)" % r.choice(EDGE + [0x100000000, -0x100000000, 0x7FFFFFFFFFFFFFFF, 0x123456789AB])
            if k == 1: return "(global.get $g1)"
            return "(local.get %s)" % r.choice(["$c", "$l0", "$l1", "$l2", "$l3"])
        k = r.randrange(12)
        if k < 4:
            op = r.choice(["add", "sub", "mul", "and", "or", "xor", "shl", "shr_s", "shr_u", "rotr"])
            return "(i64.%s %s %s)" % (op, self.e64(d - 1), self.e64(d - 1))
        if k == 4: return "(i64.extend_i32_s %s)" % self.e32(d - 1)
        if k == 5: return "(i64.extend_i32_u %s)" % self.e32(d - 1)
        if k == 6: return "(select %s %s %s)" % (self.e64(d - 1), self.e64(d - 1), self.e32(d - 1))
        if k == 7: return "(local.tee %s %s)" % (r.choice(["$l0", "$l1", "$l2", "$l3"]), self.e64(d - 1))
        if k == 8: return "(%s %s)" % (r.choice(["i64.load", "i64.load32_u", "i64.load16_s", "i64.load8_u", "i64.load32_s"]), self.addr(d))
        if k == 9: return "(if (result i64) %s (then %s) (else %s))" % (self.e32(d - 1), self.e64(d - 1), self.e64(d - 1))
        if k == 10: return "(i64.add (call $h2 %s) (i64.extend_i32_u (local.tee $i3 (i32.add))) )" .replace("(i32.add)", "") if False else "(call $h3 %s %s)" % (self.e64(d - 1), self.e32(d - 1))
        return "(i64.and %s %s)" % (self.e64(d - 1), self.e64(d - 1))

    def stmts(self, d, count):
        return "\n".join(self.stmt(d) for _ in range(count))

    def stmt(self, d):
        r = self.r
        k = r.randrange(22)
        if d <= 0 and k >= 9:
            k = r.randrange(9)
        if k == 0: return "(local.set %s %s)" % (r.choice(["$i0", "$i1", "$i2", "$i3"]), self.e32(3))
        if k == 1: return "(local.set %s %s)" % (r.choice(["$l0", "$l1", "$l2", "$l3"]), self.e64(3))
        if k == 2: return "(global.set $g0 %s)" % self.e32(3)
        if k == 3: return "(global.set $g0 (i32.add (global.get $g0) (i32.const %d)))" % self.c32()
        if k == 4: return "(global.set $g1 %s)" % self.e64(3)
        if k == 5: return "(%s %s %s)" % (r.choice(["i32.store", "i32.store8", "i32.store16"]), self.addr(2), self.e32(3))
        if k == 6: return "(%s %s %s)" % (r.choice(["i64.store", "i64.store32", "i64.store8"]), self.addr(2), self.e64(3))
        if k == 7:
            v = r.choice(["$i0", "$i1", "$i2", "$i3"])
            return "(local.set %s (i32.add (local.get %s) (i32.const %d)))" % (v, v, self.c32())
        if k == 8: return "(drop %s)" % self.e32(3)
        if k in (9, 10, 11):
            return "(if %s (then %s %s) (else %s %s))" % (self.e32(3), self.stmts(d - 1, r.randint(0, 3)), self.pad(), self.stmts(d - 1, r.randint(0, 2)), self.pad())
        if k in (12, 13, 14) and self.loops < 3:
            # A loop with its own counter, which nothing else writes.
            self.loops += 1
            c = "$n%d" % self.loops
            l, out = self.name(), self.name()
            self.labels.append(out)
            body = self.stmts(d - 1, r.randint(1, 4))
            self.labels.pop()
            self.loops -= 1
            times = r.randint(1, 4)
            form = r.randrange(3)
            start = "(local.set %s (i32.const 0))" % c
            if form == 0:
                return "%s (block %s (loop %s %s %s (br_if %s (i32.lt_u (local.tee %s (i32.add (local.get %s) (i32.const 1))) (i32.const %d)))))" % (start, out, l, body, self.pad(), l, c, c, times)
            if form == 1:
                return "%s (block %s (loop %s (br_if %s (i32.ge_s (local.get %s) (i32.const %d))) %s %s (local.set %s (i32.add (local.get %s) (i32.const 1))) (br %s)))" % (start, out, l, out, c, times, body, self.pad(), c, c, l)
            return "%s (block %s (loop %s %s (local.set %s (i32.add (local.get %s) (i32.const 1))) %s (br_if %s (i32.ne (local.get %s) (i32.const %d)))))" % (start, out, l, body, c, c, self.pad(), l, c, times)
        if k == 15 and self.labels:
            return "(br_if %s %s)" % (r.choice(self.labels), self.e32(3))
        if k == 16:
            a, b, c = self.name(), self.name(), self.name()
            self.labels.append(c)
            s1, s2 = self.stmts(d - 1, 1), self.stmts(d - 1, 1)
            self.labels.pop()
            s3 = self.stmts(d - 1, 1)
            return "(block %s (block %s (block %s (br_table %s %s %s %s (i32.add %s (i32.const %d)))) %s %s (br %s)) %s %s) %s" % (c, b, a, a, b, c, r.choice([a, b, c]), self.e32(2), r.choice([0, 0, 1, -1, 5]), s1, self.pad(), c, s2, self.pad(), s3)
        if k == 17:
            l = self.name()
            self.labels.append(l)
            s = self.stmts(d - 1, r.randint(1, 3))
            self.labels.pop()
            return "(block %s %s %s)" % (l, s, self.pad())
        if k == 18:
            # Two values through a block.
            l = self.name()
            return "(block %s (result i32 i64) (br_if %s %s %s %s) (drop) (drop) %s %s) (local.set $l0) (local.set $i0)" % (l, l, self.e32(2), self.e64(2), self.e32(2), self.e32(2), self.e64(2))
        if k == 19: return "(local.set $l1 (i64.add (local.get $l1) (call $h3 %s %s)))" % (self.e64(2), self.e32(2))
        if k == 20: return "(call $h2 %s) (local.set $i1) (local.set $l2)" % self.e64(2)
        return "(if (i32.eq (i32.and %s (i32.const 63)) (i32.const 5)) (then (return %s)))" % (self.e32(2), self.e64(2))

HEAD = """(module
  (memory (export "memory") 1)
  (global $g0 (mut i32) (i32.const 3)) (global $g1 (mut i64) (i64.const 5))
  (func $h1 (param i32 i32) (result i32) (i32.xor (i32.mul (local.get 0) (i32.const 31)) (local.get 1)))
  (func $h2 (param i64) (result i64 i32) (i64.add (local.get 0) (i64.const 1)) (i32.wrap_i64 (i64.shr_u (local.get 0) (i64.const 7))))
  (func $h3 (param i64 i32) (result i64) (if (result i64) (i32.and (local.get 1) (i32.const 1)) (then (i64.sub (local.get 0) (i64.extend_i32_s (local.get 1)))) (else (i64.rotl (local.get 0) (i64.const 9)))))
  (func (export "sum") (result i64) (local $i i32) (local $s i64)
    (loop $n (local.set $s (i64.add (i64.mul (local.get $s) (i64.const 1099511628211)) (i64.load (local.get $i))))
      (br_if $n (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 8))) (i32.const 8192))))
    (i64.xor (local.get $s) (i64.xor (global.get $g1) (i64.extend_i32_u (global.get $g0)))))
"""

def module(seed, far_locals, deep, junk):
    g = Gen(seed, junk)
    body = g.stmts(3, g.r.randint(3, 7))
    end = "(i64.xor (i64.xor (local.get $l0) (i64.rotl (local.get $l1) (i64.const 13))) (i64.xor (i64.add (local.get $l2) (local.get $l3)) (i64.extend_i32_u (i32.add (i32.add (local.get $i0) (local.get $i1)) (i32.xor (local.get $i2) (local.get $i3))))))"
    pad = "(local " + " ".join(["i64"] * 5000) + ")\n" if far_locals else ""
    own = "(local $i0 i32) (local $i1 i32) (local $i2 i32) (local $i3 i32) (local $l0 i64) (local $l1 i64) (local $l2 i64) (local $l3 i64) (local $n1 i32) (local $n2 i32) (local $n3 i32) (local $junk i32) (local $base i32) (local $res i64)"
    init = "(local.set $base (i32.const 2048)) (local.set $i0 (local.get $b)) (local.set $l0 (local.get $c))"
    inner = "(func $inner (param $a i32) (param $b i32) (param $c i64) (result i64) %s %s\n%s\n%s\n%s)" % (pad, own, init, body, end)
    if deep:
        below = "\n".join("(i64.const %d)" % i for i in range(4200))
        drops = "(drop)" * 4200
        # The same body once more, with the operands below it.
        g2 = Gen(seed, junk)
        body2 = g2.stmts(3, g2.r.randint(3, 7))
        inner = "(func $inner (param $a i32) (param $b i32) (param $c i64) (result i64) %s %s\n%s\n%s\n(block $deep (result i64)\n%s\n%s)\n(local.set $res) %s (local.get $res))" % (pad, own, init, below, body2.replace("(return ", "(br $deep "), end, drops)
    return HEAD + inner + '\n  (func (export "f") (param i32 i32 i64) (result i64) (call $inner (local.get 0) (local.get 1) (local.get 2))))\n'

if __name__ == "__main__":
    seed, folder = int(sys.argv[1]), sys.argv[2]
    for name, args in (("plain", (False, False, False)), ("vars", (True, False, False)), ("deep", (False, True, False)), ("both", (True, True, False)), ("long", (False, False, True))):
        open("%s/%d-%s.wat" % (folder, seed, name), "w").write(module(seed, *args))
