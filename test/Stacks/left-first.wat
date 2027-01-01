;; Joined by left.wat. What it says behind its suspend stands in a register.
(module
  (import "env" "stop" (tag $stop))
  (import "env" "say" (func $say (param i32)))
  (import "env" "table" (table 1 funcref))
  (elem (i32.const 0) func $run)
  (func $run (local $x i32) (local.set $x (i32.const 7)) (suspend $stop) (call $say (local.get $x))))
