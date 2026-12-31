;; A script engine of a later day: it asks ScriptHost for functions that this app does not have, and does without them.
(module
  (import "guest" "zone" (func $zone (param i64) (result i32)))
  (import "guest" "big" (func $big (param i32) (result i64)))
  (import "guest" "note" (func $note (param i32 i32)))
  (memory (export "memory") 1)
  ;; The answer of a script: two bytes, for good and for null.
  (data (i32.const 0) "\02\00\00\00\00\00")
  (func (export "guest_start") (param i32 i32 i32) (result i32)
    (call $note (i32.const 0) (i32.const 1))
    (i32.and (i32.eq (call $zone (i64.const 0)) (i32.const -52)) (i64.eq (call $big (i32.const 0)) (i64.const -52))))
  (func (export "guest_room") (param i32) (result i32) (i32.const 1024))
  (func (export "guest_run") (export "guest_call") (param i32 i32) (result i32) (i32.const 0))
  (func (export "guest_done") (param i32 i32 i32))
  (func (export "guest_collect"))
  (func (export "guest_forget") (result i32) (i32.const 0)))
