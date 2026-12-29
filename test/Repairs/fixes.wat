;; A compiled plugin that repairs Tax with the code of the app, plus 1, and traps for 13.
(module
  (import "guest:rules/rules" "tax" (func $old (param i32) (result i32)))
  (memory (export "memory") 1)
  (func (export "guest:fixes/fixes#tax") (param i32) (result i32)
    (if (i32.eq (local.get 0) (i32.const 13)) (then unreachable))
    (i32.add (call $old (local.get 0)) (i32.const 1)))
  (func (export "guest:fixes/fixes#half") (param i32) (result i32) (i32.const 7)))
