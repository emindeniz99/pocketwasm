;; Prints lines of nothing for as long as it may.
(module (import "wasi_snapshot_preview1" "fd_write" (func $write (param i32 i32 i32 i32) (result i32))) (memory (export "memory") 1)
  (data (i32.const 8) "\n") (data (i32.const 16) "\08\00\00\00\01\00\00\00")
  (func (export "frame") (loop $l (drop (call $write (i32.const 1) (i32.const 16) (i32.const 1) (i32.const 32))) (br $l))))
