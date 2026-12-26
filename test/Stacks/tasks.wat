;; Tasks that stand still and go on in any order: run.sh. Without the lines that end in "objects" it needs no garbage collection.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (import "stacks-1" "end" (func $end (param i32)))
  (import "stacks-1" "own" (func $own (param i32 externref)))
  (type $box (struct (field i32) (field (ref null $box)))) ;; objects
  (table (export "table") 10 funcref)
  (elem (i32.const 9) $counts)
  (elem (i32.const 0) $task $child $spin $wrong $lazy $deeper $self $deep)
  (memory (export "memory") 40)
  (global $seed (mut i32) (i32.const 1))
  (global $next (export "made") (mut i32) (i32.const 0))
  (func $random (result i32)
    (global.set $seed (i32.add (i32.mul (global.get $seed) (i32.const 1103515245)) (i32.const 12345)))
    (i32.shr_u (global.get $seed) (i32.const 8)))
  ;; Suspends below five waiting calls that all have a value to keep.
  (func $deep (param $n i32) (param $v i32) (result i32)
    (if (result i32) (i32.eqz (local.get $n))
      (then (call $suspend) (i32.add (i32.mul (local.get $v) (i32.const 3)) (i32.const 1)))
      (else (i32.add (i32.mul (call $deep (i32.sub (local.get $n) (i32.const 1)) (i32.add (local.get $v) (local.get $n))) (i32.const 5)) (local.get $n)))))
  (func $litter (local $n i32) (local.set $n (i32.const 60)) (loop $l (drop (struct.new $box (local.get $n) (ref.null $box))) (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))) ;; objects
  (func $task (param $i i32) (local $x i32) (local $n i32) (local $w v128) (local $c i32) (local $over i32)
    (local $o (ref null $box)) ;; objects
    (local.set $x (local.get $i))
    (local.set $n (i32.add (i32.rem_u (i32.mul (local.get $i) (i32.const 7)) (i32.const 13)) (i32.const 1)))
    (loop $l
      (local.set $x (i32.add (i32.mul (local.get $x) (i32.const 31)) (local.get $n)))
      (if (i32.eqz (i32.and (local.get $n) (i32.const 3))) (then (local.set $x (i32.add (local.get $x) (call $deep (i32.const 5) (local.get $x))))))
      (local.set $o (struct.new $box (local.get $x) (struct.new $box (local.get $i) (ref.null $box)))) ;; objects
      (call $litter) ;; objects
      (local.set $w (i32x4.splat (local.get $x)))
      (local.set $x (i32.const 0)) ;; objects
      (call $suspend)
      (local.set $c (local.get $x))
      (local.set $c (struct.get $box 0 (local.get $o))) ;; objects
      (if (i32.ne (local.get $c) (i32x4.extract_lane 3 (local.get $w))) (then unreachable))
      (if (i32.ne (struct.get $box 0 (struct.get $box 1 (local.get $o))) (local.get $i)) (then unreachable)) ;; objects
      (local.set $x (struct.get $box 0 (local.get $o))) ;; objects
      (local.set $n (i32.sub (local.get $n) (i32.const 1)))
      (br_if $l (local.get $n)))
    (if (i32.eqz (i32.rem_u (local.get $i) (i32.const 5))) (then
      (local.set $c (call $new (i32.const 1) (local.get $i)))
      (loop $l
        (local.set $over (call $resume (local.get $c)))
        (call $suspend)
        (br_if $l (i32.eqz (local.get $over))))
      (local.set $x (i32.xor (local.get $x) (i32.load offset=1310720 (i32.mul (local.get $i) (i32.const 4)))))))
    (i32.store offset=65536 (i32.mul (local.get $i) (i32.const 4)) (local.get $x)))
  (func $child (param $i i32) (local $y i32) (local $k i32)
    (local.set $y (i32.mul (local.get $i) (i32.const 3)))
    (local.set $k (i32.const 3))
    (loop $l
      (local.set $y (i32.add (i32.mul (local.get $y) (i32.const 7)) (local.get $k)))
      (call $suspend)
      (br_if $l (local.tee $k (i32.sub (local.get $k) (i32.const 1)))))
    (i32.store offset=1310720 (i32.mul (local.get $i) (i32.const 4)) (local.get $y)))
  ;; Gives how many came to their end. The word at 4,096 + i is 1 for each.
  (func (export "tasks") (param $seed i32) (param $count i32) (result i32) (local $slot i32) (local $r i32) (local $id i32) (local $ended i32)
    (global.set $seed (local.get $seed))
    (loop $l
      (local.set $r (call $random))
      (local.set $slot (i32.mul (i32.and (local.get $r) (i32.const 63)) (i32.const 8)))
      (if (i32.eqz (i32.load (local.get $slot))) (then
        (local.set $id (global.get $next))
        (global.set $next (i32.add (local.get $id) (i32.const 1)))
        (i32.store offset=4 (local.get $slot) (local.get $id))
        (i32.store (local.get $slot) (call $new (i32.const 0) (local.get $id))))
      (else (if (i32.eqz (i32.rem_u (i32.shr_u (local.get $r) (i32.const 7)) (i32.const 199))) (then
        ;; One whose child is left behind goes too: the child stays until the end.
        (call $end (i32.load (local.get $slot)))
        (i32.store (local.get $slot) (i32.const 0)))
      (else (if (call $resume (i32.load (local.get $slot))) (then
        (i32.store8 offset=4096 (i32.load offset=4 (local.get $slot)) (i32.const 1))
        (local.set $ended (i32.add (local.get $ended) (i32.const 1)))
        (i32.store (local.get $slot) (i32.const 0))))))))
      (br_if $l (local.tee $count (i32.sub (local.get $count) (i32.const 1)))))
    (local.get $ended))
  ;; ---- time, limits and mistakes
  (func $lazy (param i32) (loop $l (call $suspend) (br $l)))
  (func $spin (param i32) (loop $l (br $l)))
  (func $wrong (param i32) (call $suspend) (unreachable))
  (func $deeper (param $n i32) (if (local.get $n) (then (call $deeper (i32.sub (local.get $n) (i32.const 1)))) (else (call $suspend))))
  (func $self (param i32) (drop (call $resume (local.get 0))))
  (global $turned (export "turned") (mut i32) (i32.const 0))
  (func (export "turns") (param $n i32) (result i32) (local $s i32)
    (local.set $s (call $new (i32.const 4) (i32.const 0)))
    (loop $l (global.set $turned (i32.add (global.get $turned) (i32.const 1)))
      (drop (call $resume (local.get $s))) (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (i32.const 7))
  (func (export "one") (param $f i32) (param $argument i32) (result i32) (local $s i32)
    (local.set $s (call $new (local.get $f) (local.get $argument)))
    (drop (call $resume (local.get $s)))
    (call $resume (local.get $s)))
  (func (export "bomb") (param $f i32) (param $argument i32) (result i32)
    (loop $l (drop (call $resume (call $new (local.get $f) (local.get $argument)))) (br $l)) (unreachable))
  (func (export "never") (result i32) (loop $l (call $end (call $new (i32.const 4) (i32.const 0))) (br $l)) (unreachable))
  (func (export "suspend") (call $suspend))
  (func (export "resume") (param i32) (result i32) (call $resume (local.get 0)))
  ;; A sum in both halves of a vector, for two calls that take turns.
  (func (export "wide") (param $n i32) (result i32) (local $w v128)
    (loop $l
      (local.set $w (i32x4.add (local.get $w) (i32x4.splat (local.get $n))))
      (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (i32.add (i32x4.extract_lane 0 (local.get $w)) (i32.mul (i32.const 3) (i32x4.extract_lane 3 (local.get $w)))))
  (func (export "own") (param i32) (call $own (local.get 0) (ref.null extern)))
  ;; Two stacks that count their turns, in calls of their own.
  (global $first (mut i32) (i32.const 0)) (global $second (mut i32) (i32.const 0)) (global $counted (mut i32) (i32.const 0))
  (func $counts (param $n i32) (local $i i32)
    (loop $l
      (local.set $i (i32.add (local.get $i) (i32.const 1)))
      (global.set $counted (i32.add (global.get $counted) (i32.add (i32.mul (local.get $i) (i32.const 100)) (i32.const 1))))
      (call $suspend)
      (br_if $l (i32.lt_u (local.get $i) (local.get $n)))))
  (func (export "keep") (param $n i32)
    (global.set $first (call $new (i32.const 9) (local.get $n))) (global.set $second (call $new (i32.const 9) (local.get $n))))
  (func (export "next") (result i32)
    (global.set $counted (i32.const 0)) (drop (call $resume (global.get $first))) (drop (call $resume (global.get $second)))
    (i32.div_u (global.get $counted) (i32.const 2)))
  (func (export "ended") (result i32) (local $s i32)
    (local.set $s (call $new (i32.const 5) (i32.const 0)))
    (drop (call $resume (local.get $s))) (drop (call $resume (local.get $s))) (call $resume (local.get $s)))
  ;; n + ... + 1 + the sum to 1,000, with n calls that wait.
  (func $down (export "down") (param $n i32) (result i32)
    (if (result i32) (local.get $n) (then (i32.add (local.get $n) (call $down (i32.sub (local.get $n) (i32.const 1))))) (else (call $sum (i32.const 1000)))))
  (func $sum (export "sum") (param $n i32) (result i32) (local $s i32)
    (loop $l (local.set $s (i32.add (local.get $s) (local.get $n))) (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1))))) (local.get $s)))
