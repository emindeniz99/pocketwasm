;; Puts C# functions into the table of another module, where stacks-1 can make stacks of them.
(module
  (import "stacks-1" "end" (func $end (param i32)))
  (import "e" "wait" (func $wait (param i32)))
  (import "env" "table" (table 10 funcref))
  (elem (i32.const 8) $end $wait))
