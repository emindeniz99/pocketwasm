;; For Program.cs: values of the game in a variable, a global and a table. It converts none into objects of its own, so they stay the numbers that C# gave, as in Dart's and Java's modules. tools/lower has nothing to do here.
(module
  ;; A new value, and whether it gets the right three back.
  (import "game" "make" (func $make (result externref)))
  (import "game" "check" (func $check (param externref externref externref) (result i32)))
  (import "game" "later" (func $later (result externref)))
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (table $tasks funcref (elem $task $waits))
  (table $values 1000 externref)
  (global $good (mut i32) (i32.const 0))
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
  ;; A stack with three in its variables stands still while $n others come and go.
  (func $task (param i32) (local $a externref) (local $b externref) (local $c externref)
    (local.set $a (call $make)) (local.set $b (call $make)) (local.set $c (call $make))
    (call $suspend)
    (global.set $good (call $check (local.get $a) (local.get $b) (local.get $c))))
  (func (export "in_stack") (param $n i32) (result i32) (local $s i32)
    (local.set $s (call $new (i32.const 0) (i32.const 0)))
    (drop (call $resume (local.get $s)))
    (loop $again
      (drop (call $make))
      (br_if $again (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (drop (call $resume (local.get $s)))
    (global.get $good))
  ;; The result of the game comes to a stack, or to a call, that goes on much later.
  (func $waits (param i32) (global.set $value (call $later)))
  (func (export "stack_waits") (param $n i32) (result externref) (local $s i32)
    (local.set $s (call $new (i32.const 1) (i32.const 0)))
    (drop (call $resume (local.get $s)))
    (loop $again
      (drop (call $make))
      (br_if $again (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (drop (call $resume (local.get $s)))
    (global.get $value))
  (func (export "call_waits") (result externref) (call $later))
  ;; These do not call the game.
  (func (export "put") (param $i i32) (param $x externref) (table.set $values (i32.rem_u (local.get $i) (i32.const 1000)) (local.get $x)))
  (func (export "at") (param $i i32) (result externref) (table.get $values (local.get $i)))
  (func (export "clear") (table.fill $values (i32.const 0) (ref.null extern) (i32.const 1000)) (global.set $value (ref.null extern))))
