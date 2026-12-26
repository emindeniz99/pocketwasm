#!/usr/bin/env python3
"""bombs.py OUT: small components that ask a reader for much: work that doubles with each step, long lists that are searched, depth. OUT/NAME.wasm. 'bin' ones are written byte by byte, for wasm-tools reads no text that is wrong."""
import os, subprocess, sys
out = sys.argv[1]; os.makedirs(out, exist_ok=True)
def u(n):
    b = b""
    while True:
        x = n & 127; n >>= 7
        if n: b += bytes([x | 128])
        else: return b + bytes([x])
def s33(n): # a number of a type
    b = b""
    while True:
        x = n & 127; n >>= 7
        if n == 0 and not x & 64: return b + bytes([x])
        b += bytes([x | 128])
s = lambda t: u(len(t)) + (t if isinstance(t, bytes) else t.encode())
sec = lambda i, b: bytes([i]) + s(b)
H = b"\0asm\x0d\0\x01\0"; CORE = b"\0asm\x01\0\0\0"
go = CORE + sec(1, b"\x01\x60\0\x01\x7f") + sec(3, b"\x01\0") + sec(7, b"\x01\x02go\0\0") + sec(10, b"\x01\x04\0\x41\x07\x0b")
def end(first_core=0, instances=0, funcs=0, types=0, cores=0): # go() that gives 7, behind whatever stands before it
    return sec(1, go) + sec(2, b"\x01\0" + u(first_core) + b"\0") + sec(6, b"\x01\0\0\x01" + u(cores) + s("go")) + sec(7, b"\x01\x40\0\0\x79") + sec(8, b"\x01\0\0" + u(funcs) + b"\0" + u(types)) + sec(11, b"\x01\0" + s("go") + b"\x01" + u(0) + b"\0")
write = lambda name, b: open(os.path.join(out, name + ".wasm"), "wb").write(b)
vec = lambda all: u(len(all)) + b"".join(all)

# Components that make two of the one before: 2 ** N instances.
for n in (12, 16, 24, 60):
    b = H
    for k in range(n): b = H + sec(4, b) + (sec(5, b"\x02\0\0\0\0\0\0") if k else sec(1, go) + sec(2, b"\x01\0\0\0"))
    write("instances-that-double-%d" % n, H + sec(4, b) + sec(5, b"\x01\0\0\0") + end())
# The same with components beside each other, not in each other.
for n in (12, 24, 60):
    b = H + sec(4, H + sec(1, go) + sec(2, b"\x01\0\0\0"))
    for k in range(n): b += sec(4, H + sec(6, b"\x01\x04\x02\x01" + u(k)) + sec(5, b"\x02\0\0\0\0\0\0"))
    write("instances-beside-each-other-%d" % n, b + sec(5, b"\x01\0" + u(n) + b"\0") + end())
# Types of instances that have two of the one before.
for n in (12, 20, 60):
    all = [b"\x42\0"] + [b"\x42\x03\x02\x03\x02\x01" + u(k) + b"\x04\0\x01a\x05\0" + b"\x04\0\x01b\x05\0" for k in range(n)]
    write("types-of-instances-that-double-%d" % n, H + sec(7, vec(all)) + sec(10, b"\x01\0" + s("x") + b"\x05" + u(n)) + end(types=n + 1))
# Lists of pairs of lists, in a call between two components: what looks through the parts sees 2 ** N.
def dag(n, name):
    types = "(type $t0 u8) " + " ".join("(type $l%d (list $t%d)) (type $t%d (tuple $l%d $l%d))" % (k, k, k + 1, k, k) for k in range(n)); t = "$t%d" % n
    text = f'''(component (component $B {types} (core module $M (memory (export "m") 1) (func (export "f") (param i32 i32 i32 i32) (result i32) (i32.const 7)) (func (export "r") (param i32 i32 i32 i32) (result i32) (i32.const 8)))
      (core instance $i (instantiate $M)) (func (export "f") (param "x" {t}) (result u32) (canon lift (core func $i "f") (memory (core memory $i "m")) (realloc (core func $i "r"))))) (instance $b (instantiate $B))
      (core module $M (memory (export "m") 1)) (core instance $m (instantiate $M)) (core func $f (canon lower (func $b "f") (memory (core memory $m "m"))))
      (core module $A (import "" "f" (func (param i32 i32 i32 i32) (result i32))) (func (export "go") (result i32) (call 0 (i32.const 0) (i32.const 0) (i32.const 0) (i32.const 0)))) (core instance $a (instantiate $A (with "" (instance (export "f" (func $f)))))) (func (export "go") (result u32) (canon lift (core func $a "go"))))'''
    p = subprocess.run(["wasm-tools", "parse", "-", "-o", os.path.join(out, name + ".wasm")], input=text.encode(), capture_output=True); print(p.stderr.decode()[:300], end="")
for n in (12, 20, 24, 60): dag(n, "types-that-double-%d" % n)
# Depth: a list of a list .., a type of an instance in the type of an instance .., the type of a module in one ..
for n in (90, 5000, 100000): write("lists-in-lists-%d" % n, H + sec(7, vec([b"\x70\x7d"] + [b"\x70" + s33(k) for k in range(n - 1)])) + end(types=n))
for n in (90, 5000, 60000): write("types-in-types-%d" % n, H + sec(7, b"\x01" + b"\x42\x01\x01" * n + b"\x42\0") + end(types=1))
for n in (90, 5000, 100000): write("types-of-modules-in-types-%d" % n, H + sec(3, b"\x01" + b"\x50\x01\x01" * n + b"\x60\0\0") + end())
# Lists that somebody searches: types of functions that are all different, exports that are looked for by name.
def sigs(n):
    def one(k): t = bytes([0x7F, 0x7E, 0x7D, 0x7C][k >> 2 * i & 3] for i in range(9)); return b"\x60" + s(t) + b"\0"
    return CORE + sec(1, vec([one(k) for k in range(n)]))
for n in (5000, 20000, 40000): write("types-of-functions-%d" % n, H + sec(1, go) + sec(1, sigs(n)) + sec(2, b"\x01\0\0\0") + sec(6, b"\x01\0\0\x01\0" + s("go")) + sec(7, b"\x01\x40\0\0\x79") + sec(8, b"\x01\0\0\0\0\0") + sec(11, b"\x01\0" + s("go") + b"\x01\0\0"))
for n in (3000, 20000, 60000):
    names = [s("%05d" % k) for k in range(n)]
    a = CORE + sec(1, b"\x01\x60\0\0") + sec(3, b"\x01\0") + sec(7, vec([x + b"\0\0" for x in names])) + sec(10, b"\x01\x02\0\x0b")
    c = CORE + sec(1, b"\x01\x60\0\0") + sec(2, vec([b"\0" + x + b"\0\0" for x in names]))
    write("names-that-are-looked-for-%d" % n, H + sec(1, a) + sec(1, c) + sec(2, b"\x01\0\0\0") + sec(2, b"\x01\0\x01\x01\0\x12\0") + end(2, cores=2))
# Many instances of a module that says it has much.
for n in (1000, 20000):
    big = CORE + sec(6, u(3000) + b"\x7f\0\x41\0\x0b" * 3000); write("instances-of-a-large-module-%d" % n, H + sec(1, big) + sec(2, vec([b"\0\0\0"] * n)) + end(1, cores=n))
# A small file that is a large module: one body, many instances of the module, each written again.
for n in (100, 1000, 4000):
    body = b"\0" + b"\x01" * 20000 + b"\x0b"; m = CORE + sec(1, b"\x01\x60\0\0") + sec(2, b"\x01\x01a\x01t\x01\x70\0\x01") + sec(3, b"\x01\0") + sec(8, b"\0") + sec(10, b"\x01" + s(body))
    t = CORE + sec(4, b"\x01\x70\0\x01") + sec(7, b"\x01\x01t\x01\0")
    write("one-body-written-often-%d" % n, H + sec(1, t) + sec(1, m) + sec(2, b"\x01\0\0\0") + sec(2, vec([b"\0\x01\x01\x01a\x12\0"] * n)) + end(2, cores=n + 1))
