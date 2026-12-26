;; Says why, without a new line behind it, and breaks.
(module (import "wasi_snapshot_preview1" "fd_write" (func $write (param i32 i32 i32 i32) (result i32))) (memory (export "memory") 1)
  (data (i32.const 64) "no gold mine") (data (i32.const 16) "\40\00\00\00\0c\00\00\00")
  (func $say (drop (call $write (i32.const 2) (i32.const 16) (i32.const 1) (i32.const 32))))
  (func (export "start") (call $say) (unreachable)) (func (export "frame") (call $say) (unreachable)))
