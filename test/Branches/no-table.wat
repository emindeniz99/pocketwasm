;; Wants a stack and has no table: Program.cs.
(module (import "stacks-1" "new" (func $new (param i32 i32) (result i32))) (export "new" (func $new)) (func (export "make") (result i32) (call $new (i32.const 0) (i32.const 0))))
