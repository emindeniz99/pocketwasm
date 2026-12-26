;; The instance has two functions, and the component says one.
(component
  (core module $M (func (export "f") (result i32) (i32.const 1)) (func (export "g") (result i32) (i32.const 2)))
  (core instance $m (instantiate $M))
  (func $f (result u32) (canon lift (core func $m "f")))
  (func $g (result u32) (canon lift (core func $m "g")))
  (instance $i (export "open" (func $f)) (export "secret" (func $g)))
  (export "i" (instance $i) (instance (export "open" (func (result u32))))))
