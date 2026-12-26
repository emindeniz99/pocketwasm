#!/usr/bin/env python3
"""frames.py: writes a module whose functions call themselves and are made to take much more of the thread's stack than tools/to-csharp charges for them, once they are C#."""
import random
r = random.Random(1); out = []
def add(name, params, locals_, before, after="", results="i32"):
    p = " ".join(["i32"] * params); out.append('(func $%s (export "%s") (param %s) (result i32) (local %s) (if (i32.eqz (local.get 0)) (then (return (i32.const 0)))) %s (local.set 1 (call $%s (i32.sub (local.get 0) (i32.const 1)) %s)) %s (i32.rotl (i32.add (local.get 1) (i32.load (i32.and (local.get 1) (i32.const 1023)))) (i32.const 1)))' % (name, name, p, locals_, before, name, " ".join("(local.get %d)" % (i % 2) for i in range(1, params)), after))
add("small", 1, "i32", "")
# clang makes a loop of a function that only adds to what it calls, so what comes back is turned.
# Few variables and a long body: each value in between is a variable of its own in a build without optimization.
add("long", 1, "i32 i32", " ".join("(local.set 2 (i32.add (i32.mul (local.get 2) (i32.load offset=%d (i32.and (local.get 2) (i32.const 1023)))) (i32.const %d)))" % (4 * i, i) for i in range(400)))
add("stores", 1, "i32 i32", " ".join("(i32.store offset=%d (i32.and (local.get 2) (i32.const 1023)) (i32.rotl (local.get 0) (local.get 2)))" % (4 * i) for i in range(400)))
# One deep expression.
def tree(d): return "(i32.load offset=%d (i32.const 0))" % (4 * r.randrange(1000)) if d == 0 else "(i32.%s %s %s)" % (r.choice(["add", "xor", "mul"]), tree(d - 1), tree(d - 1))
add("tree", 1, "i32 i32", "(local.set 2 %s)" % tree(8), "(local.set 1 (i32.add (local.get 1) (local.get 2)))")
n = 200; add("many", 1, "i32 " + "i32 " * n, " ".join("(local.set %d (i32.load offset=%d (i32.const 0)))" % (i + 2, 4 * i) for i in range(n)), " ".join("(local.set 1 (i32.xor (local.get 1) (local.get %d)))" % (i + 2) for i in range(n)))
add("wide", 60, "i32", "")
add("doubles", 1, "i32" + " f64" * 60, " ".join("(local.set %d (f64.div (f64.load offset=%d (i32.const 0)) (f64.convert_i32_u (local.get 0))))" % (i + 2, 8 * i) for i in range(60)), " ".join("(local.set 1 (i32.xor (local.get 1) (i32.trunc_sat_f64_s (local.get %d))))" % (i + 2) for i in range(60)))
add("longs", 1, "i32 i64", " ".join("(local.set 2 (i64.add (i64.rem_u (local.get 2) (i64.const %d)) (i64.load offset=%d (i32.const 0))))" % (i + 3, 8 * i) for i in range(200)))
# Many calls: each has a place for what it gives.
out.append("(func $tiny (param i32) (result i32) (i32.add (local.get 0) (i32.load (i32.const 0))))")
add("calls", 1, "i32 i32", " ".join("(local.set 2 (i32.add (local.get 2) (call $tiny (local.get 2))))" for i in range(300)))
add("jumps", 1, "i32 i32", " ".join("(block $a (block $b (br_table $a $b $a (local.get 2))) (local.set 2 (i32.add (local.get 2) (i32.const %d))))" % i for i in range(200)))
out.append('(func $table (export "table") (param i32) (result i32) (if (i32.eqz (local.get 0)) (then (return (i32.const 0)))) (i32.rotl (call_indirect (type $t) (i32.sub (local.get 0) (i32.const 1)) (i32.const 0)) (i32.const 1)))')
out.append('(func $turn (export "turn") (param i32) (result i32) (if (i32.eqz (local.get 0)) (then (return (i32.const 0)))) (i32.rotl (call $back (i32.sub (local.get 0) (i32.const 1))) (i32.const 1)))')
# $a is C# and $b is not: see -only.
out.append('(func $a (export "both") (param i32) (result i32) (if (i32.eqz (local.get 0)) (then (return (i32.const 0)))) (i32.rotl (call $b (i32.sub (local.get 0) (i32.const 1))) (i32.const 1)))')
out.append('(func $b (param i32) (result i32) (if (i32.eqz (local.get 0)) (then (return (i32.const 0)))) (i32.rotl (call $a (i32.sub (local.get 0) (i32.const 1))) (i32.const 1)))')
print('(module (type $t (func (param i32) (result i32))) (import "e" "back" (func $back (type $t))) (memory (export "memory") 1) (table 1 funcref) (elem (i32.const 0) $table)\n' + "\n".join(out) + ")")
