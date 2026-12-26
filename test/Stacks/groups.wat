;; Stacks of two objects inside each other, and places where one has no room: run.sh.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (import "stacks-1" "end" (func $end (param i32)))
  (import "two" "new" (func $new2 (param i32 i32) (result i32)))
  (import "two" "resume" (func $resume2 (param i32) (result i32)))
  (import "game" "nothing" (func $nothing (param i32)))
  (import "game" "back" (func $back))
  (table 7 funcref)
  (elem (i32.const 0) $outer $inner $nothing $calls $below $ends)
  (global $log (mut i32) (i32.const 0))
  (func $say (param $n i32) (global.set $log (i32.or (i32.shl (global.get $log) (i32.const 4)) (local.get $n))))
  ;; Its suspend goes past the resume of the other object.
  (func $inner (param i32) (call $say (i32.const 2)) (call $suspend) (call $say (i32.const 3)))
  (func $outer (param i32)
    (call $say (i32.const 1)) (drop (call $resume2 (call $new2 (i32.const 1) (i32.const 0))))
    (call $say (i32.const 4)) (call $suspend) (call $say (i32.const 5)))
  (func (export "through") (result i32) (local $s i32)
    (global.set $log (i32.const 0))
    (local.set $s (call $new (i32.const 0) (i32.const 0)))
    (if (call $resume (local.get $s)) (then unreachable)) (call $say (i32.const 10))
    (if (call $resume (local.get $s)) (then unreachable)) (call $say (i32.const 11))
    (if (i32.eqz (call $resume (local.get $s))) (then unreachable))
    (global.get $log))
  ;; The one in the middle ends with the one around it.
  (func (export "half") (local $s i32)
    (local.set $s (call $new (i32.const 0) (i32.const 0)))
    (drop (call $resume (local.get $s))) (call $end (local.get $s)))
  (global $me (mut i32) (i32.const 0))
  (func $ends (param i32) (call $end (global.get $me)))
  (func (export "itself")
    (global.set $me (call $new (i32.const 5) (i32.const 0))) (drop (call $resume (global.get $me))))
  ;; An exception leaves each stack, and takes it along: the numbers stay small.
  (tag $error (param i32)) ;; exceptions
  (func $throws (param i32) (throw $error (local.get 0))) ;; exceptions
  (func $try (param i32) (result i32) (local $s i32) ;; exceptions
    (local.set $s (call $new (i32.const 6) (local.get 0))) ;; exceptions
    (if (i32.gt_u (local.get $s) (i32.const 1)) (then (return (i32.const 0)))) ;; exceptions
    (block $h (result i32) (try_table (catch $error $h) (drop (call $resume (local.get $s)))) (i32.const -1)) (i32.eq (local.get 0))) ;; exceptions
  (elem (i32.const 6) $throws) ;; exceptions
  (func (export "thrown") (result i32) (local $i i32) (local $good i32) ;; exceptions
    (loop $l ;; exceptions
      (local.set $good (i32.add (local.get $good) (call $try (local.get $i)))) ;; exceptions
      (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 300)))) ;; exceptions
    (local.get $good)) ;; exceptions
  (func (export "csharp") (drop (call $new (i32.const 2) (i32.const 0))))
  (func $calls (param i32) (call $back))
  (func (export "suspend") (call $suspend))
  (func (export "border") (drop (call $resume (call $new (i32.const 3) (i32.const 0)))))
  ;; Suspends below n calls, and goes on below m calls.
  (func $below (param $n i32)
    (if (local.get $n) (then (call $below (i32.sub (local.get $n) (i32.const 1)))) (else (call $suspend))))
  (func $deep (param $m i32) (param $s i32) (result i32)
    (if (result i32) (local.get $m) (then (call $deep (i32.sub (local.get $m) (i32.const 1)) (local.get $s))) (else (call $resume (local.get $s)))))
  (func (export "deep") (param $n i32) (param $m i32) (param $first i32) (result i32) (local $s i32)
    (local.set $s (call $new (i32.const 4) (local.get $n)))
    (if (i32.eqz (local.get $first)) (then (drop (call $resume (local.get $s)))))
    (call $deep (local.get $m) (local.get $s))))
