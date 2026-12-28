(module
  (import "lower" "box" (func $box (param i32) (result externref)))
  (import "game" "name" (func $name (param externref) (result i32)))
  ;; Asks the game for the name of the object in place i of the store's list. The game never gave this module any object.
  (func (export "look") (param i32) (result i32) (call $name (call $box (i32.add (i32.const 0x60000000) (local.get 0)))))
)
