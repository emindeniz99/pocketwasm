;; What left.wat gets from C# when it runs already.
(module
  (import "game" "say" (func $say (param i32)))
  (func (export "say") (param i32) (call $say (local.get 0)))
  (func (export "late") (param i32) (call $say (local.get 0))))
