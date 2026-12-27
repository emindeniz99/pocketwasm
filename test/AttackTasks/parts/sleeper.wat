;; A program that sleeps with WASI 0.3.
(component
  (import "wasi:clocks/monotonic-clock@0.3.0" (instance $c (export "wait-for" (func async (param "how-long" u64)))))
  (core module $Memory (memory (export "m") 1)) (core instance $mem (instantiate $Memory)) (alias core export $mem "m" (core memory $m))
  (core func $wait (canon lower (func $c "wait-for"))) (core func $aside (canon lower (func $c "wait-for") async)) (core func $ret (canon task.return (result u32)))
  (core module $M (import "" "wait" (func $wait (param i64))) (import "" "aside" (func $aside (param i64) (result i32))) (import "" "ret" (func $ret (param i32)))
    (func (export "nap") (param i32) (call $wait (i64.const 1000000)) (call $wait (i64.const 2000000)) (call $ret (i32.add (local.get 0) (i32.const 1))))
    ;; begins n sleeps and says so at once
    (func (export "naps") (param i32) (local i32) (local.set 1 (local.get 0)) (loop $l (drop (call $aside (i64.const 1000000))) (br_if $l (local.tee 1 (i32.sub (local.get 1) (i32.const 1))))) (call $ret (local.get 0)))
    (func (export "breaks") (param i32) (unreachable)))
  (core instance $i (instantiate $M (with "" (instance (export "wait" (func $wait)) (export "aside" (func $aside)) (export "ret" (func $ret))))))
  (func (export "nap") async (param "n" u32) (result u32) (canon lift (core func $i "nap") async)) (func (export "naps") async (param "n" u32) (result u32) (canon lift (core func $i "naps") async)) (func (export "breaks") async (param "n" u32) (result u32) (canon lift (core func $i "breaks") async)))
