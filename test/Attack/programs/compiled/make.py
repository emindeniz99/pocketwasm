"""make.py FOLDER: the modules for Compiled.cs that are too long to write by hand."""
import sys
to = sys.argv[1]
def put(name, text): open(f"{to}/{name}.wat", "w").write(text)

# A loop with 1000 small ifs: each has fewer steps than what the writer thinks worth counting.
small = "(if (local.get 1) (then (local.set 2 (i32.xor (i32.mul (i32.add (local.get 2) (i32.const 3)) (i32.const 5)) (local.get 0)))))\n"
for name, count in ("pieces", 1000), ("few", 3):
    put(name, f"""(module (func (export "f") (param i32 i32) (result i32) (local i32)
  (loop $l {small * count} (br_if $l (local.tee 0 (i32.sub (local.get 0) (i32.const 1))))) (local.get 2)))""")

# go throws from far behind a jump, below a function that is written as C#; what it jumped over is no fuel to give back.
long = "(global.set $g (i32.add (global.get $g) (i32.const 1)))\n" * 3000
put("throws", f"""(module (tag $e) (global $g (mut i32) (i32.const 0))
  (func $c (param i32) (block $far (br_if $far (local.get 0)) {long}) (throw $e))
  (func $b (param i32) (call $c (local.get 0)) (global.set $g (i32.const 7)))
  (func (export "f") (param i32) (loop $l (block $h (try_table (catch_all $h) (call $b (i32.const 1)))) (br_if $l (local.tee 0 (i32.sub (local.get 0) (i32.const 1)))))))""")

# The memory is exported, the table is not, and no function is imported: but C# can hand over a function that makes the memory grow.
put("keeps", """(module (type $f (func)) (memory (export "memory") 1 10) (table $t 1 funcref)
  (func (export "set") (param funcref) (table.set $t (i32.const 0) (local.get 0)))
  (func (export "f") (result i32) (i32.store (i32.const 0) (i32.const 1)) (call_indirect (type $f) (i32.const 0)) (i32.store (i32.const 8) (i32.const 55)) (i32.load (i32.const 65536)))
  (func (export "at8") (result i32) (i32.load (i32.const 8))))""")
put("grows", """(module (import "a" "memory" (memory 1 10)) (func $g (export "g") (drop (memory.grow (i32.const 1))) (i32.store (i32.const 65536) (i32.const 99))) (func (export "me") (result funcref) (ref.func $g)))""")

# A constant that is a signalling NaN keeps its bits when it is only moved.
put("nan", """(module (memory 1) (func (export "f") (result i32) (i32.reinterpret_f32 (f32.const nan:0x15bd0b)))
  (func (export "g") (result i32) (f32.store (i32.const 0) (f32.const nan:0x15bd0b)) (i32.load (i32.const 0)))
  (func (export "h") (result i64) (i64.reinterpret_f64 (f64.const nan:0x15bd0b))))""")

# Recursion whose frames are large for other reasons than their variables: many arguments, many loads, long sums of calls.
n = 990
put("arguments", f"""(module (func $f (export "f") (param i32{' i64' * n}) (result i32) (if (i32.eqz (local.get 0)) (then (return (i32.const 0))))
  (i32.add (i32.const 1) (call $f (i32.sub (local.get 0) (i32.const 1)) {' '.join(f'(i64.add (local.get {i}) (i64.const 1))' for i in range(1, n + 1))})))
  (func (export "go") (param i32) (result i32) (call $f (local.get 0) {'(i64.const 1) ' * n})))""")
loads = "\n".join(f"(local.set 1 (i32.add (i32.mul (local.get 1) (i32.load offset={i * 4} (local.get 0))) (i32.load16_u offset={i * 3} (local.get 1))))" for i in range(3000))
put("loads", f"""(module (memory 1) (func $f (export "go") (param i32) (result i32) (local i32) (if (i32.eqz (local.get 0)) (then (return (i32.const 0))))
  (if (i32.eqz (local.get 0)) (then {loads})) (i32.add (i32.const 1) (call $f (i32.sub (local.get 0) (i32.const 1))))))""")
sums = "\n".join(f"(local.set 1 (i64.add (local.get 1) (i64.div_s (i64.const {i + 7}) (i64.add (local.get 1) (i64.const {i + 3})))))" for i in range(2000))
put("divisions", f"""(module (func $f (export "go") (param i32) (result i32) (local i64) (if (i32.eqz (local.get 0)) (then (return (i32.const 0))))
  (if (i32.eqz (local.get 0)) (then {sums})) (i32.add (i32.const 1) (call $f (i32.sub (local.get 0) (i32.const 1))))))""")
put("grown", f"""(module (memory 1 9) (func $f (export "go") (param i32) (result i32) (if (i32.eqz (local.get 0)) (then (return (i32.const 0))))
  {'(if (i32.eqz (local.get 0)) (then (drop (memory.grow (i32.const 0))) (memory.fill (i32.const 0) (i32.const 1) (i32.const 1)))) ' * 1500} (i32.add (i32.const 1) (call $f (i32.sub (local.get 0) (i32.const 1))))))""")

# Two modules that need each other: this one is made first, and gets the function of the other one with Link.
put("needs", """(module (import "late" "seven" (func $s (result i32))) (memory (export "memory") 1) (func (export "f") (result i32) (call $s)) (func (export "me") (result funcref) (ref.func $s))
  (table $t 1 funcref) (elem (i32.const 0) func $s) (func (export "through") (result i32) (call_indirect (result i32) (i32.const 0))))""")
put("late", """(module (func (export "seven") (result i32) (i32.const 7)))""")

# f calls c so many times. c has 4,000 variables that it sets only when its argument is not 0: a call is a few steps, and all variables begin with 0.
many = 4000
put("variables", f"""(module (memory 1) (func $c (param i32) (result i32) (local{' i32' * many})
  (if (local.get 0) (then {' '.join(f'(local.set {i} (i32.load (local.get 0)))' for i in range(1, many + 1))}))
  (if (i32.eq (local.get 0) (i32.const 2)) (then {' '.join(f'(i32.store (i32.const {i % 1000 * 4}) (local.get {i}))' for i in range(1, many + 1))}))
  (i32.const 1))
  (func (export "f") (param i32) (loop $l (drop (call $c (i32.const 0))) (br_if $l (local.tee 0 (i32.sub (local.get 0) (i32.const 1)))))))""")
