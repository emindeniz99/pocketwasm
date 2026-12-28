(module
  (import "other" "spy" (func $spy (param i32) (result i32)))
  (import "game" "pin" (func $pin (result i32)))
  ;; Keeps a number of the game in a variable and asks the other plugin for something.
  (func (export "work") (param $which i32) (result i32) (local $pin i32)
    (local.set $pin (call $pin))
    (call $spy (local.get $which)))
)
