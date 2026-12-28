(module
  (import "lower" "whole" (func $whole (param i32 i32) (result i32)))
  (import "game" "say" (func $say (param i32 i32) (result i32)))
  (memory 1)
  ;; The function of the game goes out under the name that the core calls back.
  (export "lower.slow" (func $say))
  (func (export "go") (result i32) (call $whole (i32.const 0) (i32.const 5)))
)
