;; Mistakes with stacks, and calls whose registers and functions grow and shrink while they stand still: Program.cs.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (import "stacks-1" "own" (func $own (param i32 externref)))
  (import "game" "ask" (func $ask (param i32) (result i32)))
  (table (export "table") 3 funcref)
  (elem (i32.const 0) $grows $long $asks)
  (global $sum (mut i32) (i32.const 0))
  ;; 400 variables, and stands still.
  (func $many (result i32) (local i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32
      i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32
      i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32
      i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32 i32)
    (local.set 0 (i32.const 3)) (local.set 150 (i32.const 4))
    (call $suspend)
    (i32.mul (local.get 0) (local.get 150)))
  ;; Stands still below n calls.
  (func $deep (param $n i32) (result i32)
    (if (result i32) (local.get $n)
      (then (i32.add (local.get $n) (call $deep (i32.sub (local.get $n) (i32.const 1)))))
      (else (call $suspend) (i32.const 0))))
  ;; First many registers in one call, then few in many calls.
  (func $grows (param $n i32) (global.set $sum (call $many)) (global.set $sum (i32.add (global.get $sum) (call $deep (local.get $n)))))
  (func $long (param i64))
  (func $asks (param i32) (global.set $sum (call $ask (local.get 0))))
  (func (export "sum") (result i32) (global.get $sum))
  (func (export "make") (param i32 i32) (result i32) (call $new (local.get 0) (local.get 1)))
  (func (export "resume") (param i32) (result i32) (call $resume (local.get 0)))
  (func (export "own") (param i32 externref) (call $own (local.get 0) (local.get 1)))
  ;; The same without stacks: two calls that go on in turn.
  (func $rounds (param $n i32) (loop $l (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1))))))
  (func $wide (result i32) (local i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64
      i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64)
    (local.set 90 (i64.const 5)) (call $rounds (i32.const 1000)) (i32.wrap_i64 (local.get 90)))
  (func $down (param $n i32) (result i32)
    (if (result i32) (local.get $n)
      (then (i32.add (local.get $n) (call $down (i32.sub (local.get $n) (i32.const 1)))))
      (else (call $rounds (i32.const 1000)) (i32.const 0))))
  (func (export "turns") (result i32) (i32.add (call $wide) (call $down (i32.const 10))))
  (func (export "rounds") (param i32) (result i32) (call $rounds (local.get 0)) (local.get 0))
  (func (export "asks") (param i32) (result i32) (call $ask (local.get 0))))
