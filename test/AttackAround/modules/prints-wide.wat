;; Prints 60,000 letters without a new line, again and again.
(module (import "wasi_snapshot_preview1" "fd_write" (func $write (param i32 i32 i32 i32) (result i32))) (memory (export "memory") 1)
  (data (i32.const 16) "\00\02\00\00\60\ea\00\00")
  (func (export "frame") (memory.fill (i32.const 512) (i32.const 120) (i32.const 60000)) (loop $l (drop (call $write (i32.const 1) (i32.const 16) (i32.const 1) (i32.const 32))) (br $l))))
