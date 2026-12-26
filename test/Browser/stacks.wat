;; Interpreted: a stack whose function ends in a trap, and whether it is still there behind that.
(module
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (table funcref (elem $dies))
  (global $one (mut i32) (i32.const 0))
  (func $dies (param i32) unreachable)
  (func (export "go") (global.set $one (call $new (i32.const 0) (i32.const 0))) (drop (call $resume (global.get $one))))
  (func (export "again") (result i32) (call $resume (global.get $one))))
