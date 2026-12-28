;; A plugin of a later day: a game of today has "there", and not "tomorrow".
(module
  (import "own" "tomorrow" (func $tomorrow (param i32) (result i32)))
  (import "own" "there" (func $there (result i32)))
  (func (export "tries") (result i32) (call $tomorrow (i32.const 1)))
  (func (export "asks") (result i32) (call $there)))
