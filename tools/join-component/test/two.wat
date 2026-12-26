;; Each component has a context of its own, a number that lives as long as a call. The outer one keeps 7 while it calls the inner one, which has to find 0 and leaves 9. test/Types.cs wants 700.
(component
  (component $inner
    (core func $get (canon context.get i32 0))
    (core func $set (canon context.set i32 0))
    (core module $m
      (import "" "get" (func $get (result i32))) (import "" "set" (func $set (param i32)))
      (func (export "f") (result i32) (call $get) (call $set (i32.const 9))))
    (core instance $i (instantiate $m (with "" (instance (export "get" (func $get)) (export "set" (func $set))))))
    (func (export "f") (result u32) (canon lift (core func $i "f"))))
  (instance $inner (instantiate $inner))
  (core func $get (canon context.get i32 0))
  (core func $set (canon context.set i32 0))
  (core func $f (canon lower (func $inner "f")))
  (core module $m
    (import "" "get" (func $get (result i32))) (import "" "set" (func $set (param i32))) (import "" "f" (func $f (result i32)))
    (func (export "g") (result i32) (local $was i32)
      (call $set (i32.const 7))
      (local.set $was (call $f))
      (i32.add (local.get $was) (i32.mul (call $get) (i32.const 100)))))
  (core instance $i (instantiate $m (with "" (instance (export "get" (func $get)) (export "set" (func $set)) (export "f" (func $f))))))
  (func (export "context") (result u32) (canon lift (core func $i "g"))))
