;; Stacks that sleep at a place of the memory until another one wakes them, or their time is over: run.sh, with WASM_ATOMICS.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (import "stacks-1" "wait" (func $wait))
  (table 2 funcref)
  (elem (i32.const 0) $sleeps $wakes)
  (memory (export "memory") 1 1 shared)
  ;; Sleeps at 0, for a time below zero without end, and writes why it woke up.
  (func $sleeps (param i32)
    (i32.store (i32.add (i32.const 16) (i32.mul (local.get 0) (i32.const 4)))
      (i32.add (i32.const 10) (memory.atomic.wait32 (i32.const 0) (i32.const 0) (if (result i64) (i32.eq (local.get 0) (i32.const 2)) (then (i64.const 5000)) (else (i64.const -1)))))))
  (func $wakes (param i32) (i32.store (i32.const 32) (memory.atomic.notify (i32.const 0) (local.get 0))))
  ;; Three sleep, the third for a time. One wakes the first of them, a later one the next. The turns that each took, as digits.
  (func (export "f") (result i32) (local $a i32) (local $b i32) (local $c i32) (local $r i32)
    (local.set $a (call $new (i32.const 0) (i32.const 0))) (local.set $b (call $new (i32.const 0) (i32.const 1))) (local.set $c (call $new (i32.const 0) (i32.const 2)))
    (local.set $r (call $resume (local.get $a)))
    (local.set $r (i32.add (i32.mul (local.get $r) (i32.const 10)) (call $resume (local.get $b))))
    (local.set $r (i32.add (i32.mul (local.get $r) (i32.const 10)) (call $resume (local.get $c))))
    (drop (call $resume (call $new (i32.const 1) (i32.const 1))))
    (local.set $r (i32.add (i32.mul (local.get $r) (i32.const 10)) (call $resume (local.get $b))))
    (local.set $r (i32.add (i32.mul (local.get $r) (i32.const 10)) (call $resume (local.get $a))))
    ;; Until the time of the third is over.
    (call $wait)
    (local.set $r (i32.add (i32.mul (local.get $r) (i32.const 10)) (call $resume (local.get $c))))
    (drop (call $resume (call $new (i32.const 1) (i32.const 5))))
    (i32.add (i32.mul (local.get $r) (i32.const 10)) (call $resume (local.get $b)))))
