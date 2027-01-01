;; A plugin that asks what the app has, and one of its functions of an object, as a class with [Guest] gives them. The game is not here, so the answer is no.
(module
  (import "guest:game/game" "HAS-gift" (func $has (result i32)))
  (import "guest:game/game" "gift" (func $gift (param i32)))
  (import "guest:game/game" "[method]hero.hp" (func $hp (param i32) (result i32)))
  (func (export "play") (result i32) call $has if i32.const 5 call $gift end i32.const 7 call $hp))
