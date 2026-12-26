;; For Program.cs: values of the game in a variable, a global and a table. It converts none into objects of its own, so they stay the numbers that C# gave, as in Dart's and Java's modules. tools/lower has nothing to do here.
(module
  ;; A new value, and whether it gets the right three back.
  (import "game" "make" (func $make (result externref)))
  (import "game" "check" (func $check (param externref externref externref) (result i32)))
  (table $values 1000 externref)
  (global $value (mut externref) (ref.null extern))
  (memory (export "memory") 1)
  ;; $n others come and go meanwhile.
  (func (export "values") (param $n i32) (result i32) (local $a externref)
    (local.set $a (call $make))
    (global.set $value (call $make))
    (table.set $values (i32.const 2) (call $make))
    (loop $again
      (drop (call $make))
      (br_if $again (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (call $check (local.get $a) (global.get $value) (table.get $values (i32.const 2))))
  (func (export "in_variable") (param $n i32) (result i32) (local $a externref) (local $b externref) (local $c externref)
    (local.set $a (call $make)) (local.set $b (call $make)) (local.set $c (call $make))
    (loop $again
      (drop (call $make))
      (br_if $again (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (call $check (local.get $a) (local.get $b) (local.get $c)))
  ;; These do not call the game.
  (func (export "put") (param $i i32) (param $x externref) (table.set $values (i32.rem_u (local.get $i) (i32.const 1000)) (local.get $x)))
  (func (export "at") (param $i i32) (result externref) (table.get $values (local.get $i)))
  (func (export "clear") (table.fill $values (i32.const 0) (ref.null extern) (i32.const 1000)) (global.set $value (ref.null extern))))
