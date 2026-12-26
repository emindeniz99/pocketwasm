;; 9,999 timers wait, and "loop" cancels one that is not there, again and again.
(module (import "host" "$after$2" (func $after (param i64 i64) (result i64))) (import "host" "$cancel$1" (func $cancel (param i64) (result i64)))
  (func (export "fill") (param i64) (result i64) (local $i i32)
    (loop $l (drop (call $after (i64.const 0) (i64.const 0x4270000000000000))) (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 9999))))
    (i64.const 0))
  (func (export "loop") (result i64) (loop $l (drop (call $cancel (i64.const 0x4000000000000000))) (br $l)) (i64.const 0)))
