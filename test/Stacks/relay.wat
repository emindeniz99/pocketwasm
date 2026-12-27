;; Gives on what it imports, so that another module can have two objects of the class Stacks.
(module
  (import "stacks-1" "new" (func (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func (param i32) (result i32)))
  (import "stacks-1" "suspend" (func))
  (import "stacks-1" "end" (func (param i32)))
  (export "new" (func 0)) (export "resume" (func 1)) (export "suspend" (func 2)) (export "end" (func 3)))
