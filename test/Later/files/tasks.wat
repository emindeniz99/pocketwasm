;; A thousand tasks by turns, each with an answer of the game in its middle. The module makes and resumes them itself: docs/stacks.md.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (import "stacks-1" "wait" (func $wait))
  (import "game" "ask" (func $ask (param i32) (result i32)))
  (table 1 funcref) (elem (i32.const 0) $task)
  (memory (export "memory") 1)
  (global $sum (mut i32) (i32.const 0))
  ;; Every hundredth asks the game, whose answer is 42. The others add their number.
  (func $task (param $n i32)
    (call $suspend)
    (global.set $sum (i32.add
      (if (result i32) (i32.rem_u (local.get $n) (i32.const 100)) (then (local.get $n)) (else (call $ask (local.get $n))))
      (global.get $sum))))
  (func (export "work") (param $n i32) (result i32) (local $i i32) (local $left i32) (local $went i32) (local $how i32)
    (loop $l
      (i32.store (i32.mul (local.get $i) (i32.const 4)) (call $new (i32.const 0) (local.get $i)))
      (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $n))))
    (loop $round
      (local.set $i (i32.const 0)) (local.set $left (i32.const 0)) (local.set $went (i32.const 0))
      (loop $l
        (if (i32.load (i32.mul (local.get $i) (i32.const 4)))
          (then
            (local.set $how (call $resume (i32.load (i32.mul (local.get $i) (i32.const 4)))))
            (if (i32.eq (local.get $how) (i32.const 1)) (then (i32.store (i32.mul (local.get $i) (i32.const 4)) (i32.const 0))) (else (local.set $left (i32.const 1))))
            (if (i32.ne (local.get $how) (i32.const 2)) (then (local.set $went (i32.const 1))))))
        (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $n))))
      (if (i32.and (local.get $left) (i32.eqz (local.get $went))) (then (call $wait)))
      (br_if $round (local.get $left)))
    (global.get $sum)))
