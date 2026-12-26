;; Stacks that ask the game, whose answers come later: run.sh.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (import "stacks-1" "end" (func $end (param i32)))
  (import "stacks-1" "wait" (func $wait))
  (import "game" "ask" (func $ask (param i32) (result i32)))
  (import "game" "thing" (func $thing (result externref)))
  (table 4 funcref)
  (elem (i32.const 0) $asks $thinks $wrong $waits)
  (memory (export "memory") 1)
  ;; Asks four times, in the middle of a sum, below some calls, and as the last thing of a function.
  (func $deep (param $n i32) (param $x i32) (result i32)
    (if (result i32) (local.get $n)
      (then (i32.add (local.get $n) (call $deep (i32.sub (local.get $n) (i32.const 1)) (local.get $x))))
      (else (call $ask (local.get $x)))))
  (func $last (param $x i32) (result i32) (return_call $ask (local.get $x))) ;; tail
  (func $asks (param $id i32) (local $sum i32) (local $k i32)
    (loop $l
      (local.set $sum (i32.add (i32.mul (local.get $sum) (i32.const 31))
        (i32.add (call $ask (i32.add (i32.mul (local.get $id) (i32.const 16)) (local.get $k)))
          (call $deep (i32.rem_u (local.get $id) (i32.const 5)) (i32.add (i32.mul (local.get $id) (i32.const 16)) (i32.const 9))))))
      (if (i32.and (local.get $id) (i32.const 1)) (then (call $suspend)))
      (local.set $sum (i32.xor (local.get $sum) (call $last (local.get $id)))) ;; tail
      (br_if $l (i32.lt_u (local.tee $k (i32.add (local.get $k) (i32.const 1))) (i32.const 4))))
    (i32.store (i32.add (i32.const 1024) (i32.mul (local.get $id) (i32.const 4))) (local.get $sum)))
  ;; Asks nobody, and has many turns.
  (func $thinks (param $id i32) (local $k i32)
    (loop $l (call $suspend) (br_if $l (i32.lt_u (local.tee $k (i32.add (local.get $k) (i32.const 1))) (i32.const 50))))
    (i32.store (i32.add (i32.const 1024) (i32.mul (local.get $id) (i32.const 4))) (local.get $k)))
  (func $wrong (param i32) (drop (call $thing)))
  (func $waits (param i32) (call $wait))
  ;; n stacks, every third of which thinks. How often the scheduler gave the turn back.
  (func (export "serve") (param $n i32) (result i32) (local $i i32) (local $alive i32) (local $waiting i32) (local $r i32) (local $back i32)
    (loop $l (i32.store16 (i32.mul (local.get $i) (i32.const 2)) (call $new (i32.eqz (i32.rem_u (local.get $i) (i32.const 3))) (local.get $i)))
      (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $n))))
    (loop $round
      (local.set $i (i32.const 0)) (local.set $alive (i32.const 0)) (local.set $waiting (i32.const 0))
      (loop $l
        (if (i32.load16_u (i32.mul (local.get $i) (i32.const 2))) (then
          (local.set $r (call $resume (i32.load16_u (i32.mul (local.get $i) (i32.const 2)))))
          (if (i32.eq (local.get $r) (i32.const 1)) (then (i32.store16 (i32.mul (local.get $i) (i32.const 2)) (i32.const 0)))
            (else (local.set $alive (i32.add (local.get $alive) (i32.const 1)))))
          (if (i32.eq (local.get $r) (i32.const 2)) (then (local.set $waiting (i32.add (local.get $waiting) (i32.const 1)))))))
        (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $n))))
      (if (i32.and (i32.ne (local.get $alive) (i32.const 0)) (i32.eq (local.get $alive) (local.get $waiting)))
        (then (local.set $back (i32.add (local.get $back) (i32.const 1))) (call $wait)))
      (br_if $round (local.get $alive)))
    (local.get $back))
  ;; Asks again and again without a wait.
  (func (export "circle") (local $s i32)
    (local.set $s (call $new (i32.const 0) (i32.const 1)))
    (loop $l (br_if $l (i32.eq (call $resume (local.get $s)) (i32.const 2)))))
  (func (export "one") (param $f i32) (result i32) (call $resume (call $new (local.get $f) (i32.const 1))))
  (func (export "give up") (local $s i32)
    (local.set $s (call $new (i32.const 0) (i32.const 2))) (drop (call $resume (local.get $s))) (call $end (local.get $s)))
  (func (export "nobody") (call $wait))
  (func (export "suspends") (call $suspend))
  (func (export "until") (drop (call $resume (call $new (i32.const 0) (i32.const 3)))) (call $wait))
;; One waits for the game, and one waits like a scheduler, for the same answer.
  (func (export "waits too") (result i32) (local $a i32) (local $b i32) (local $r i32)
    (local.set $a (call $new (i32.const 0) (i32.const 4))) (local.set $r (call $resume (local.get $a)))
    (local.set $b (call $new (i32.const 3) (i32.const 0))) (local.set $r (i32.add (i32.mul (local.get $r) (i32.const 10)) (call $resume (local.get $b))))
    (call $wait)
    (i32.add (i32.mul (local.get $r) (i32.const 10)) (call $resume (local.get $b))))
  (func (export "go on") (param i32) (result i32) (call $resume (local.get 0))))
