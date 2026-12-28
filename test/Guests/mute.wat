;; A script engine without a memory.
(module
  (func (export "guest_start") (param i32 i32 i32) (result i32) (i32.const 1))
  (func (export "guest_room") (param i32) (result i32) (i32.const 1024))
  (func (export "guest_run") (export "guest_call") (param i32 i32) (result i32) (i32.const 0))
  (func (export "guest_done") (param i32 i32 i32))
  (func (export "guest_collect"))
  (func (export "guest_forget") (result i32) (i32.const 0)))
