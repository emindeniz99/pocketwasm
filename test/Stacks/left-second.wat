;; Joined by left.wat when the first one is gone, with a function of the same type.
(module
  (import "env" "stop" (tag $stop))
  (import "env" "say" (func $say (param i32)))
  (import "env" "table" (table 1 funcref))
  (elem (i32.const 0) func $run)
  (func $run (local $x i32) (local.set $x (i32.const 99)) (suspend $stop) (call $say (i32.add (local.get $x) (i32.const 1)))))
