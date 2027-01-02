(module
  (import "$root" "[stream-write-0]f"
    (func $write_sync (param i32 i32 i32) (result i32)))
  (import "$root" "[async-lower][stream-write-0]f"
    (func $write_async (param i32 i32 i32) (result i32)))
  (memory (export "memory") 1)
  (func (export "use")
    (drop (call $write_sync (i32.const 0) (i32.const 0) (i32.const 0)))
    (drop (call $write_async (i32.const 0) (i32.const 0) (i32.const 0)))))
