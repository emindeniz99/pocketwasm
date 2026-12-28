(module
  (import "lower" "clean" (func $clean (param i32 i32 i32) (result i32)))
  (import "lower" "whole" (func $whole (param i32 i32) (result i32)))
  (import "lower" "wait" (func $wait (param i32 i64 i32 i32) (result i32)))
  (func (export "go") (param i32 i32 i32) (result i32) (call $clean (local.get 0) (local.get 1) (local.get 2)))
  (func (export "whole") (param i32 i32) (result i32) (call $whole (local.get 0) (local.get 1)))
  (func (export "wait") (param i32 i64 i32 i32) (result i32) (call $wait (local.get 0) (local.get 1) (local.get 2) (local.get 3)))
  (export "again" (func $whole)) (export "c" (func $clean))
)
