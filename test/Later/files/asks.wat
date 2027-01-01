;; A plugin of a later day asks what this app has, before it calls it: HAS-gift for gift, docs/doors.md. Each answer is one digit: a function of the game, one that no app has yet, and the same of the engine's own "app", where what is missing gives -52 and never says that it is there.
(module
  (import "game" "HAS-luck" (func $has-luck (result i32)))
  (import "game" "HAS-gift" (func $has-gift (result i32)))
  (import "game" "gift" (func $gift (param i32)))
  (import "app" "HAS-time" (func $has-time (result i32)))
  (import "app" "HAS-tomorrow" (func $has-tomorrow (result i32)))
  (import "app" "tomorrow" (func $tomorrow (result i32)))
  (func (export "asks") (result i32)
    call $has-gift if i32.const 5 call $gift end
    call $has-luck i32.const 10 i32.mul call $has-gift i32.add
    i32.const 10 i32.mul call $has-time i32.add
    i32.const 10 i32.mul call $has-tomorrow i32.add)
  (func (export "forgets") i32.const 5 call $gift)
  (func (export "tries") (result i32) call $tomorrow))
