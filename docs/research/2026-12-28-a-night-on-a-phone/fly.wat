;; A plugin for each frame: 1,000 steps of a random number, each kept in the memory, and how often it ran.
(module
  (memory (export "memory") 1)
  (global $x (mut i32) (i32.const 1))
  (global $frames (mut i32) (i32.const 0))
  (func (export "state") (result i32) (global.get $x))
  (func (export "frames") (result i32) (global.get $frames))
  (func (export "frame") (param f32) (local $i i32) (local $v i32)
    (local.set $v (global.get $x))
    (loop $on
      (local.set $v (i32.xor (local.get $v) (i32.shl (local.get $v) (i32.const 13))))
      (local.set $v (i32.xor (local.get $v) (i32.shr_u (local.get $v) (i32.const 17))))
      (local.set $v (i32.xor (local.get $v) (i32.shl (local.get $v) (i32.const 5))))
      (i32.store (i32.shl (local.get $i) (i32.const 2)) (local.get $v))
      (local.set $i (i32.add (local.get $i) (i32.const 1)))
      (br_if $on (i32.lt_u (local.get $i) (i32.const 1000))))
    (global.set $x (local.get $v))
    (global.set $frames (i32.add (global.get $frames) (i32.const 1)))))
