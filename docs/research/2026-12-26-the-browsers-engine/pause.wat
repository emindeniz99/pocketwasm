;; What a paused call would be (pause.mjs): an endless loop with a counter whose cold path calls a function that waits. $glue stands for browser.jslib's inward and outward.
(module
  (import "e" "wait" (func $wait (result i64)))
  (global $fuel (mut i64) (i64.const 0))
  (global $rounds (export "rounds") (mut i64) (i64.const 0))
  (func (export "endless") (param i64)
    (global.set $fuel (local.get 0))
    (loop $again
      (global.set $fuel (i64.sub (global.get $fuel) (i64.const 6)))
      (if (i64.lt_s (global.get $fuel) (i64.const 0)) (then (global.set $fuel (call $wait))))
      (global.set $rounds (i64.add (global.get $rounds) (i64.const 1)))
      (br_if $again (i64.lt_u (global.get $rounds) (i64.const -1))))))
