"""casts.py COUNT SEED FOLDER: modules full of casts, tests of types and jumps that depend on them. A compiler that leaves out a cast it has seen before must not be wrong about where a jump comes from. Gives a line in base64 for each, for smith.mjs."""
import base64, os, random, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
count, seed, folder = int(sys.argv[1]), int(sys.argv[2]), sys.argv[3]
head = """(module
(rec (type $a (sub (struct (field (mut i32))))) (type $b (sub $a (struct (field (mut i32)) (field (mut i32))))) (type $c (sub $a (struct (field (mut i32)) (field (mut i64))))) (type $d (sub $b (struct (field (mut i32)) (field (mut i32)) (field (mut i32))))) (type $e (array (mut i32))))
(global $s (mut i32) (i32.const 1)) (global $acc (export "acc") (mut i32) (i32.const 0)) (global $left (mut i32) (i32.const 0))
(func $rnd (result i32) (global.set $s (i32.add (i32.mul (global.get $s) (i32.const 1103515245)) (i32.const 12345))) (i32.shr_u (global.get $s) (i32.const 16)))
(func $note (param i32) (global.set $acc (i32.add (i32.mul (global.get $acc) (i32.const 31)) (local.get 0))))
(func $go (result i32) (global.set $left (i32.sub (global.get $left) (i32.const 1))) (i32.gt_s (global.get $left) (i32.const 0)))
(func $make (param i32) (result anyref)
  (block $6 (block $5 (block $4 (block $3 (block $2 (block $1 (block $0 (br_table $0 $1 $2 $3 $4 $5 $6 (i32.rem_u (local.get 0) (i32.const 7))))
  (return (struct.new $a (local.get 0)))) (return (struct.new $b (local.get 0) (i32.const 2)))) (return (struct.new $c (local.get 0) (i64.const 3))))
  (return (struct.new $d (local.get 0) (i32.const 4) (i32.const 5)))) (return (array.new $e (local.get 0) (i32.const 3)))) (return (ref.i31 (local.get 0)))) (ref.null any))
"""
below = {"a": "abcd", "b": "bd", "c": "c", "d": "d", "e": "e"}

def module(number):
    r = random.Random(seed * 1000003 + number)
    name = [0]
    def label(): name[0] += 1; return f"$l{name[0]}"
    def kind(): t = r.choice("aabbccdde"); return t, f"(ref {'null ' if r.random() < .5 else ''}${t})"
    def cond(d):
        k = r.random()
        if d > 0 and k < .4: return f"(ref.test {kind()[1]} {value(d - 1)})"
        if d > 0 and k < .5: return f"(ref.is_null {value(d - 1)})"
        return "(i32.and (call $rnd) (i32.const 1))"
    def value(d):
        k = r.random()
        if d <= 0 or k < .3: return f"(local.get $v{r.randrange(3)})"
        if k < .4: return f"(local.tee $v{r.randrange(3)} {value(d - 1)})"
        if k < .5: return "(call $make (call $rnd))"
        if k < .58: return f"(if (result anyref) {cond(d - 1)} (then {some(d - 1, [])} {value(d - 1)}) (else {value(d - 1)}))"
        if k < .63: return f"(select (result anyref) {value(d - 1)} {value(d - 1)} {cond(d - 1)})"
        if k < .64: return f"(ref.cast {kind()[1]} {value(d - 1)})"
        l = label(); jump = r.choice(["br_on_cast", "br_on_cast_fail"])
        def one(x): return f"({jump} {l} anyref {kind()[1]} {x})"
        # What falls through is often cast to the same type again at once, and the jump before or after it comes to the same place.
        inner = one(value(d - 1))
        for _ in range(r.randrange(3)): inner = r.choice([one, lambda x: f"(ref.cast {kind()[1]} {x})", lambda x: f"(local.tee $v{r.randrange(3)} {x})"])(inner)
        block = f"(block {l} (result anyref) {some(d - 1, [])} {inner})"
        return block if r.random() < .85 else f"(ref.cast {kind()[1]} {block})"
    def take(d):
        # Reads a field behind a cast: without the cast it would read something else.
        t = r.choice("abcd"); v = r.randrange(3)
        look = f"(call $note (struct.get ${t} {r.choice({'a': '0', 'b': '01', 'c': '0', 'd': '012'}[t])} (ref.cast (ref ${t}) (local.get $v{v}))))"
        if r.random() < .03: return look
        return f"(if (ref.test (ref ${r.choice(below[t])}) (local.get $v{v})) (then {some(d - 1, []) if r.random() < .3 else ''} {look} {look if r.random() < .3 else ''}))"
    def one(d, out):
        k = r.random()
        if d <= 0 or k < .3: return take(d)
        if k < .5: return f"(local.set $v{r.randrange(3)} {value(d - 1)})"
        if k < .6: return f"(call $note {cond(d)})"
        if k < .7: return f"(if {cond(d - 1)} (then {some(d - 1, out)}) (else {some(d - 1, out)}))"
        if k < .8 and out: return f"(br_if {r.choice(out)} {cond(d - 1)})"
        l = label()
        if k < .9: return f"(block {l} {some(d - 1, out + [l])})"
        return f"(loop {l} {some(d - 1, out)} (br_if {l} (i32.and (call $go) {cond(1)})))"
    def some(d, out): return " ".join(one(d, out) for _ in range(r.randrange(1, 4)))
    text = head
    for i in range(12):
        text += f"""(func (export "f{i}") (param i32 i32) (result i32) (local $v0 anyref) (local $v1 anyref) (local $v2 anyref)
  (global.set $s (i32.xor (local.get 0) (i32.mul (local.get 1) (i32.const 7919)))) (global.set $acc (i32.const 0)) (global.set $left (i32.const 60))
  (local.set $v0 (call $make (call $rnd))) (local.set $v1 (call $make (call $rnd))) (local.set $v2 (call $make (call $rnd)))
  {some(4, [])} {some(4, [])} (global.get $acc))\n"""
    out = os.path.join(folder, f"casts{number}.wasm")
    p = subprocess.run(["wasm-tools", "parse", "-", "-o", out], input=text + ")", text=True, capture_output=True)
    if p.returncode: sys.exit(p.stderr[:600])
    return base64.b64encode(open(out, "rb").read()).decode()
with ThreadPoolExecutor(3) as pool:
    for line in pool.map(module, range(count)): print(line, "", ";".join(["ii:i"] * 12), sep="\t")
