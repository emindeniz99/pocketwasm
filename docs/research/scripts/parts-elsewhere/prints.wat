;; Writes a short text n times.
(module
  (import "wasi_snapshot_preview1" "fd_write" (func $write (param i32 i32 i32 i32) (result i32)))
  (memory (export "memory") 1)
  (data (i32.const 0) "\10\00\00\00\0c\00\00\00")
  (data (i32.const 16) "hello world\n")
  (func (export "_start"))
  (func (export "write") (param $n i32) (result i32) (local $s i32)
    (loop $r (local.set $s (i32.or (local.get $s) (call $write (i32.const 1) (i32.const 0) (i32.const 1) (i32.const 8))))
      (br_if $r (local.tee $n (i32.sub (local.get $n) (i32.const 1))))) (local.get $s)))
