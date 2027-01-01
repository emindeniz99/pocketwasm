;; A plugin for apps of different ages: it asks before it calls what an older app may lack. "HAS-gift" asks for "gift", and "[static]hero.HAS-fly" for "[method]hero.fly", as a .wit file writes it.
(module
  (import "own" "gold" (func $gold (result i32)))
  (import "own" "HAS-gift" (func $has-gift (result i32)))
  (import "own" "gift" (func $gift (param i32)))
  ;; It asks and never calls.
  (import "own" "HAS-gold" (func $has-gold (result i32)))
  (import "own" "HAS-tomorrow" (func $has-tomorrow (result i32)))
  ;; A method, and one whose name has a point and no class.
  (import "own" "[method]hero.fly" (func $fly (param i32 i32)))
  (import "own" "[static]hero.HAS-fly" (func $has-fly (result i32)))
  (import "own" "a.b" (func $point))
  (import "own" "HAS-a.b" (func $has-point (result i32)))
  ;; It asks for what gives a boss, and not for what a boss does.
  (import "own" "HAS-boss" (func $has-boss (result i32)))
  (import "own" "boss" (func $boss (result i32)))
  (import "own" "[method]boss-object.hit" (func $hit (param i32) (result i32)))
  (import "own" "[resource-drop]boss-object" (func $drop (param i32)))
  ;; Each answer is one digit.
  (func (export "asks") (result i32)
    call $has-gift i32.const 10 i32.mul call $has-gold i32.add
    i32.const 10 i32.mul call $has-tomorrow i32.add
    i32.const 10 i32.mul call $has-fly i32.add
    i32.const 10 i32.mul call $has-point i32.add
    i32.const 10 i32.mul call $has-boss i32.add)
  (func (export "guarded") (result i32)
    call $has-gift if i32.const 5 call $gift end
    call $has-fly if i32.const 1 i32.const 2 call $fly end
    call $has-boss if call $boss call $hit drop call $boss call $drop end
    call $gold)
  (func (export "gift") i32.const 5 call $gift)
  (func (export "hit") (result i32) i32.const 1 call $hit)
  (func (export "point") call $point))
