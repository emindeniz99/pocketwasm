;; An error context goes from one component to another, which reads what it says. The converter keeps no messages, as the standard allows.
(component
  (component $A
    (core module $Memory (memory (export "m") 1) (data (i32.const 8) "sold out")) (core instance $mem (instantiate $Memory))
    (core func $new (canon error-context.new (memory (core memory $mem "m"))))
    (core module $M (import "" "new" (func $new (param i32 i32) (result i32))) (func (export "f") (result i32) (call $new (i32.const 8) (i32.const 8))))
    (core instance $i (instantiate $M (with "" (instance (export "new" (func $new))))))
    (func (export "f") (result error-context) (canon lift (core func $i "f"))))
  (component $B
    (import "f" (func $f (result error-context)))
    (core module $Memory (memory (export "m") 1) (func (export "r") (param i32 i32 i32 i32) (result i32) (i32.const 64))) (core instance $mem (instantiate $Memory))
    (core func $f (canon lower (func $f)))
    (core func $says (canon error-context.debug-message (memory (core memory $mem "m")) (realloc (core func $mem "r"))))
    (core func $drop (canon error-context.drop))
    (core module $M (import "" "f" (func $f (result i32))) (import "" "says" (func $says (param i32 i32))) (import "" "drop" (func $drop (param i32)))
      (func (export "why") (result i32) (local $e i32) (local.set $e (call $f)) (call $says (local.get $e) (i32.const 16)) (call $drop (local.get $e)) (i32.const 16)))
    (core instance $i (instantiate $M (with "" (instance (export "f" (func $f)) (export "says" (func $says)) (export "drop" (func $drop))))))
    (func (export "why") (result string) (canon lift (core func $i "why") (memory (core memory $mem "m")))))
  (instance $a (instantiate $A)) (instance $b (instantiate $B (with "f" (func $a "f"))))
  (export "why" (func $b "why")))
