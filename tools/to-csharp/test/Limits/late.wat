;; What it imports comes after it was made: Instance.Link.
(module (import "x" "g" (func $g (result i32))) (func (export "f") (result i32) (i32.add (call $g) (i32.const 5))))
