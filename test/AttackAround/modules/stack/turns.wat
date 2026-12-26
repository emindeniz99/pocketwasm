;; A module and C# that call each other: what one turn takes of the thread's own stack.
(module
  (type $t (func (param i32) (result i32)))
  (import "e" "back" (func $back (param i32) (result i32)))
  (import "e" "back-text" (func $text (param i32 i32 i32) (result i32)))
  (import "e" "other" (func $other (param i32) (result i32)))
  (tag $e)
  (memory (export "memory") 1) (data (i32.const 0) "turn")
  (table (export "table") 4 funcref) (elem (i32.const 0) $turn $back $catch $deep)
  (func $turn (export "turn") (param i32) (result i32) (if (result i32) (local.get 0) (then (i32.add (call $back (i32.sub (local.get 0) (i32.const 1))) (i32.const 1))) (else (i32.const 0))))
  (func (export "text") (param i32) (result i32) (if (result i32) (local.get 0) (then (call $text (i32.const 0) (i32.const 4) (i32.sub (local.get 0) (i32.const 1)))) (else (i32.const 0))))
  (func (export "ping") (param i32) (result i32) (if (result i32) (local.get 0) (then (call $other (i32.sub (local.get 0) (i32.const 1)))) (else (i32.const 0))))
  ;; the last one throws, and each catches and throws again
  (func $catch (export "catch") (param i32) (result i32)
    (block $c (br_if $c (i32.eqz (local.get 0))) (return (block $r (result i32) (block $k (try_table (result i32) (catch_all $k) (call $back (i32.sub (local.get 0) (i32.const 1)))) (br $r)) (throw $e))))
    (throw $e))
  (func (export "caught") (param i32) (result i32) (block $k (try_table (catch_all $k) (drop (call $catch (local.get 0)))) (return (i32.const 0))) (i32.const 7))
  ;; only in the module: takes nothing of the thread
  (func $deep (export "deep") (param i32) (result i32) (if (result i32) (local.get 0) (then (i32.add (call $deep (i32.sub (local.get 0) (i32.const 1))) (i32.const 1))) (else (i32.const 0))))
  (func (export "trap") (result i32) (unreachable)))
