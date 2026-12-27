;; In the browser: between C# and stacks.wat.
(module (import "stacks" "go" (func $go)) (func (export "go") (call $go)))
