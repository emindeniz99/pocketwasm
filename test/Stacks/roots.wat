;; What a collector that tools/lower made sees of stacks: run.sh, with WASM_LOWERED. Its objects stand at 7, 15, 23, .. from 1000 to 2000.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (import "stacks-1" "end" (func $end (param i32)))
  (import "lower" "roots" (func $roots (param i32 i32 i32 i32 i32) (result i32)))
  (table 3 funcref)
  (elem (i32.const 0) $holds $asks $nested)
  (memory (export "memory") 1)
  (global $sum (mut i32) (i32.const 0))
  ;; All that may be objects, in rooms for three: how many times 10,000, and their sum.
  (func $all (result i32) (local $i i32) (local $n i32) (local $at i32)
    (global.set $sum (i32.const 0))
    (loop $more
      (local.set $i (call $roots (i32.const 1000) (i32.const 2000) (i32.const 0) (i32.const 4) (local.get $i)))
      (local.set $at (i32.const 0))
      (block $done (loop $l
        (br_if $done (i32.eqz (i32.load (local.get $at))))
        (global.set $sum (i32.add (global.get $sum) (i32.load (local.get $at)))) (local.set $n (i32.add (local.get $n) (i32.const 1)))
        (local.set $at (i32.add (local.get $at) (i32.const 4))) (br $l)))
      (br_if $more (local.get $i)))
    (i32.add (i32.mul (local.get $n) (i32.const 10000)) (global.get $sum)))
  ;; Holds the object behind its argument, which is none itself, while it stands still.
  (func $holds (param i32) (local $x i32) (local $y i32) (local.set $x (i32.add (local.get 0) (i32.const 1))) (call $suspend) (local.set $y (local.get $x)) (call $suspend) (drop (local.get $y)))
  ;; The collector runs in a stack that holds one too.
  (func $asks (param i32) (local $x i32) (local.set $x (i32.add (local.get 0) (i32.const 1))) (i32.store (i32.const 100) (call $all)) (call $suspend) (drop (local.get $x)))
  (func $nested (param i32) (local $x i32) (local $s i32) (local.set $x (i32.add (local.get 0) (i32.const 1)))
    (local.set $s (call $new (i32.const 1) (i32.const 1070))) (drop (call $resume (local.get $s))) (call $end (local.get $s)) (drop (local.get $x)))
  ;; Four stacks: one stands still, one has not begun and has an object as its argument, one ends before, and one holds one twice.
  (func (export "f") (result i32) (local $a i32) (local $b i32) (local $c i32) (local $d i32)
    (local.set $a (call $new (i32.const 0) (i32.const 1006))) (drop (call $resume (local.get $a)))
    (local.set $b (call $new (i32.const 0) (i32.const 1015)))
    (local.set $c (call $new (i32.const 0) (i32.const 1022))) (drop (call $resume (local.get $c))) (call $end (local.get $c))
    (local.set $d (call $new (i32.const 0) (i32.const 1030))) (drop (call $resume (local.get $d))) (drop (call $resume (local.get $d)))
    (call $all))
  (func (export "in a stack") (result i32) (drop (call $resume (call $new (i32.const 2) (i32.const 1046)))) (i32.load (i32.const 100))))
