;; What the collector for modules of tools/lower sees of stacks: run.sh, with WASM_LOWERED. The heap has one page with cells of 16 bytes, and object N is the number 0x1500FF + 16 * N.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (import "stacks-1" "end" (func $end (param i32)))
  (import "lower" "clean" (func $clean (param i32 i32 i32) (result i32)))
  (table 3 funcref)
  (elem (i32.const 0) $holds $asks $nested)
  (memory (export "memory") 22)
  ;; How many objects something holds, times 10,000, and the sum of their numbers: which cells of the page have a mark after a collection.
  (func $all (result i32) (local $i i32) (local $n i32) (local $a i32)
    ;; One page, its cells, and something in it, for a page that nobody wrote to has no objects.
    (i32.store (i32.const 128) (i32.const 1)) (i32.store (i32.const 1024) (i32.const 2)) (i32.store (i32.const 0x153FFC) (i32.const 1))
    (drop (call $clean (i32.const 0) (i32.const 0x150000) (i32.const 0)))
    (loop $cell
      (local.set $a (i32.add (i32.const 0x100) (i32.shl (local.get $i) (i32.const 4))))
      (if (i32.and (i32.shr_u (i32.load8_u offset=0x150000 (i32.shr_u (local.get $a) (i32.const 6))) (i32.and (i32.shr_u (local.get $a) (i32.const 3)) (i32.const 7))) (i32.const 1))
        (then (local.set $n (i32.add (local.get $n) (i32.add (i32.const 10000) (local.get $i))))))
      (br_if $cell (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 1000))))
    (local.get $n))
  ;; Holds the object behind its argument, which is none itself, while it stands still.
  (func $holds (param i32) (local $x i32) (local $y i32) (local.set $x (i32.add (local.get 0) (i32.const 1))) (call $suspend) (local.set $y (local.get $x)) (call $suspend) (drop (local.get $y)))
  ;; The collector runs in a stack that holds one too.
  (func $asks (param i32) (local $x i32) (local.set $x (i32.add (local.get 0) (i32.const 1))) (i32.store (i32.const 100) (call $all)) (call $suspend) (drop (local.get $x)))
  (func $nested (param i32) (local $x i32) (local $s i32) (local.set $x (i32.add (local.get 0) (i32.const 1)))
    (local.set $s (call $new (i32.const 1) (i32.const 0x15015E))) (drop (call $resume (local.get $s))) (call $end (local.get $s)) (drop (local.get $x)))
  ;; Four stacks: one stands still, one has not begun and has an object as its argument, one ends before, and one holds one twice.
  (func (export "f") (result i32) (local $a i32) (local $b i32) (local $c i32) (local $d i32)
    (local.set $a (call $new (i32.const 0) (i32.const 0x15010E))) (drop (call $resume (local.get $a)))
    (local.set $b (call $new (i32.const 0) (i32.const 0x15011F)))
    (local.set $c (call $new (i32.const 0) (i32.const 0x15012E))) (drop (call $resume (local.get $c))) (call $end (local.get $c))
    (local.set $d (call $new (i32.const 0) (i32.const 0x15013E))) (drop (call $resume (local.get $d))) (drop (call $resume (local.get $d)))
    (call $all))
  (func (export "in a stack") (result i32) (drop (call $resume (call $new (i32.const 2) (i32.const 0x15014E)))) (i32.load (i32.const 100))))
