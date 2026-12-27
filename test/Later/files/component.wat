;; A component with a text and one with async. run.sh makes modules of it with the converter, for a game that knows the functions.
(component
  (import "later:game/host@1.0.0" (instance $h (export "luck" (func (result u32))) (export "ask" (func (param "a" u32) (result u32)))))
  (core module $Memory
    (memory (export "m") 1) (global $top (mut i32) (i32.const 1024))
    (func (export "cabi_realloc") (param i32 i32 i32 i32) (result i32) (local $at i32)
      (local.set $at (global.get $top)) (global.set $top (i32.add (global.get $top) (i32.and (i32.add (local.get 3) (i32.const 15)) (i32.const -16)))) (local.get $at)))
  (core instance $m (instantiate $Memory))
  (core func $luck (canon lower (func $h "luck"))) (core func $ask (canon lower (func $h "ask")))
  (core func $gives (canon task.return (result u32)))
  (core module $M
    (import "" "m" (memory 1)) (import "" "luck" (func $luck (result i32))) (import "" "ask" (func $ask (param i32) (result i32))) (import "" "gives" (func $gives (param i32)))
    (data (i32.const 32) "Hello, ")
    ;; Writes the name behind the greeting. The result is a place and a length.
    (func (export "greet") (param $at i32) (param $n i32) (result i32)
      (memory.copy (i32.const 39) (local.get $at) (local.get $n))
      (i32.store (i32.const 0) (i32.const 32)) (i32.store (i32.const 4) (i32.add (i32.const 7) (local.get $n))) (i32.const 0))
    (func (export "read") (param i32) (i32.store (local.get 0) (i32.const 0)))
    (func (export "lucky") (param $n i32) (result i32) (i32.add (local.get $n) (call $luck)))
    ;; Two answers one after the other, each later.
    (func (export "slow") (param $n i32) (call $gives (i32.add (local.get $n) (i32.add (call $ask (i32.const 1)) (call $ask (i32.const 2)))))))
  (core instance $i (instantiate $M (with "" (instance (export "m" (memory $m "m")) (export "luck" (func $luck)) (export "ask" (func $ask)) (export "gives" (func $gives))))))
  (func (export "greet") (param "name" string) (result string) (canon lift (core func $i "greet") (memory (core memory $m "m")) (realloc (core func $m "cabi_realloc")) (post-return (core func $i "read"))))
  (func (export "lucky") (param "n" u32) (result u32) (canon lift (core func $i "lucky")))
  (func (export "slow") async (param "n" u32) (result u32) (canon lift (core func $i "slow") async)))
