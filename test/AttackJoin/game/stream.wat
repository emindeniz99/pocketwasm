(component (type $s (stream u8)) (import "h" (func $h (result $s))) (core func $h (canon lower (func $h)))
  (core module $A (import "" "h" (func (result i32))) (func (export "go") (result i32) (call 0))) (core instance $a (instantiate $A (with "" (instance (export "h" (func $h)))))) (func (export "go") (result u32) (canon lift (core func $a "go"))))
