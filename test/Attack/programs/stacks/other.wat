;; Another one with a function of the same type at place 8, and other code: nobody makes a stack of it, so the word at 3,100 has to stay 0.
(module
  (import "env" "memory" (memory 1))
  (import "env" "table" (table 9 funcref))
  (elem (i32.const 8) $f)
  (func $f (param $x i32) (local $a i64) (local $b i64) (local $c i64) (local $d i64)
    (local.set $a (i64.const 1)) (local.set $b (i64.const 2)) (local.set $c (i64.const 3)) (local.set $d (i64.const 4))
    (loop $l
      (i32.store (i32.const 3100) (i32.add (i32.load (i32.const 3100)) (i32.const 1)))
      (local.set $a (i64.add (local.get $a) (local.get $b))) (local.set $c (i64.add (local.get $c) (local.get $d)))
      (br_if $l (i32.lt_u (i32.load (i32.const 3100)) (i32.const 50))))))
