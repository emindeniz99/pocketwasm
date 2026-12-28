;; A call for Walk.cs. It works, asks C#, works, asks once more and works. While it works, nobody else of the module may: $inside says who does, as the lock of a malloc would.
(module
  (type $mine (struct (field i32)))
  (import "" "ask" (func $ask (param i32 i32) (result i32)))
  (global $inside (export "inside") (mut i32) (i32.const 0))
  (global $any (export "any") (mut i32) (i32.const 0))
  (func $work (param $x i32) (local $i i32)
    (if (i32.eqz (global.get $any)) (then (if (global.get $inside) (then (unreachable))) (global.set $inside (local.get $x))))
    (loop $l (local.set $i (i32.add (local.get $i) (i32.const 1))) (br_if $l (i32.lt_u (local.get $i) (i32.const 40))))
    (if (i32.eqz (global.get $any)) (then (if (i32.ne (global.get $inside) (local.get $x)) (then (unreachable))) (global.set $inside (i32.const 0)))))
  (func $two (param $x i32) (param $deep i32) (result i32 i32) (local $a i32) (local $b i32) (local $o (ref null $mine))
    ;; Some calls stand deeper, so they take more of the stack than others.
    (if (local.get $deep) (then (return (call $two (local.get $x) (i32.sub (local.get $deep) (i32.const 1))))))
    ;; An object that only this call knows. While it is paused, the collector has to find it.
    (local.set $o (struct.new $mine (local.get $x)))
    (call $work (local.get $x)) (local.set $a (call $ask (local.get $x) (i32.const 1)))
    (call $work (local.get $x)) (local.set $b (call $ask (local.get $x) (i32.const 2)))
    (call $work (local.get $x)) (if (i32.ne (struct.get $mine 0 (local.get $o)) (local.get $x)) (then (unreachable)))
    (local.get $a) (local.get $b))
  (func (export "go") (param $x i32) (result i32 i32) (call $two (local.get $x) (i32.rem_u (local.get $x) (i32.const 5))))
  (func (export "plain") (result i32) (call $work (i32.const 99)) (i32.const 7)))
