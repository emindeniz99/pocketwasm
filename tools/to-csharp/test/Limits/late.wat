;; What it imports comes after it was made: Instance.Link.
(module (import "x" "g" (func $g)) (func (export "f") (result i32) (call $g) (i32.const 7)))
