(module
  ;; The order of these two imports decides the outcome.
  (import "$root" "[async-lower][stream-write-0]f"
    (func $write_async (param i32 i32 i32) (result i32)))
  (import "$root" "[stream-write-0]f"
    (func $write_sync (param i32 i32 i32) (result i32)))
  (import "$root" "[stream-new-0]f" (func $new (result i64)))
  (memory (export "memory") 1)
  ;; Writes one byte with the synchronous import while nobody reads.
  (func (export "run") (result i32)
    (call $write_sync
      (i32.wrap_i64 (i64.shr_u (call $new) (i64.const 32)))
      (i32.const 0)
      (i32.const 1))))
