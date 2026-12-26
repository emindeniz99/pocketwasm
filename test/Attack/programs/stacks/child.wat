;; A joined module whose function stands at place 8 and says what it does: 1 when it begins, its argument times 10 behind the first suspend.
(module
  (import "stacks-1" "suspend" (func $suspend))
  (import "env" "memory" (memory 1))
  (import "env" "table" (table 9 funcref))
  (elem (i32.const 8) $f)
  (func $f (param $x i32) (local $a i32) (local $b i32)
    (local.set $a (i32.mul (local.get $x) (i32.const 10)))
    (i32.store (i32.const 3000) (i32.add (i32.load (i32.const 3000)) (i32.const 1)))
    (call $suspend)
    (i32.store (i32.const 3004) (i32.add (i32.load (i32.const 3004)) (local.get $a)))
    (call $suspend)
    (i32.store (i32.const 3008) (i32.const 7))))
