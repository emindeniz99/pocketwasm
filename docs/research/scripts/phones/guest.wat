;; a program that changes files: each function gives the number of WASI's error, 0 when it is right. Names: a letter and six digits.
(module
  (import "wasi_snapshot_preview1" "path_create_directory" (func $mkdir (param i32 i32 i32) (result i32)))
  (import "wasi_snapshot_preview1" "path_remove_directory" (func $rmdir (param i32 i32 i32) (result i32)))
  (import "wasi_snapshot_preview1" "path_unlink_file" (func $unlink (param i32 i32 i32) (result i32)))
  (import "wasi_snapshot_preview1" "path_open" (func $open (param i32 i32 i32 i32 i32 i64 i64 i32 i32) (result i32)))
  (import "wasi_snapshot_preview1" "fd_write" (func $write (param i32 i32 i32 i32) (result i32)))
  (import "wasi_snapshot_preview1" "fd_filestat_set_size" (func $size (param i32 i64) (result i32)))
  (import "wasi_snapshot_preview1" "fd_sync" (func $sync (param i32) (result i32)))
  (import "wasi_snapshot_preview1" "fd_close" (func $close (param i32) (result i32)))
  (memory (export "memory") 32)
  ;; the name at 1024: LETTER and N
  (func $name (param $letter i32) (param $n i32) (local $i i32)
    (i32.store8 (i32.const 1024) (local.get $letter)) (local.set $i (i32.const 6))
    (loop $l (i32.store8 (i32.add (i32.const 1024) (local.get $i)) (i32.add (i32.const 48) (i32.rem_u (local.get $n) (i32.const 10))))
      (local.set $n (i32.div_u (local.get $n) (i32.const 10))) (br_if $l (local.tee $i (i32.sub (local.get $i) (i32.const 1))))))
  (func (export "folder") (param $n i32) (result i32) (call $name (i32.const 100) (local.get $n)) (call $mkdir (i32.const 3) (i32.const 1024) (i32.const 7)))
  (func (export "nofolder") (param $n i32) (result i32) (call $name (i32.const 100) (local.get $n)) (call $rmdir (i32.const 3) (i32.const 1024) (i32.const 7)))
  (func (export "remove") (param $n i32) (result i32) (call $name (i32.const 102) (local.get $n)) (call $unlink (i32.const 3) (i32.const 1024) (i32.const 7)))
  ;; opens file N to write, made when it is not there. The error, or 1000 + the number of the file
  (func $begin (export "begin") (param $n i32) (result i32) (local $e i32) (call $name (i32.const 102) (local.get $n))
    (local.set $e (call $open (i32.const 3) (i32.const 0) (i32.const 1024) (i32.const 7) (i32.const 1) (i64.const 0x1fffffff) (i64.const 0x1fffffff) (i32.const 0) (i32.const 1040)))
    (if (result i32) (local.get $e) (then (local.get $e)) (else (i32.add (i32.const 1000) (i32.load (i32.const 1040))))))
  ;; BYTES from 65536 on into an open file
  (func $put (export "put") (param $f i32) (param $bytes i32) (result i32)
    (i32.store (i32.const 1048) (i32.const 65536)) (i32.store (i32.const 1052) (local.get $bytes)) (call $write (local.get $f) (i32.const 1048) (i32.const 1) (i32.const 1056)))
  (func (export "long") (param $f i32) (param $size i64) (result i32) (call $size (local.get $f) (local.get $size)))
  (func (export "sync") (param $f i32) (result i32) (call $sync (local.get $f)))
  (func $end (export "end") (param $f i32) (result i32) (call $close (local.get $f)))
  ;; a whole file: the first error of the three calls, 100 more when it was the write, 200 more when it was the close
  (func (export "file") (param $n i32) (param $bytes i32) (result i32) (local $f i32) (local $e i32)
    (local.set $f (call $begin (local.get $n))) (if (i32.lt_u (local.get $f) (i32.const 1000)) (then (return (local.get $f)))) (local.set $f (i32.sub (local.get $f) (i32.const 1000)))
    (local.set $e (call $put (local.get $f) (local.get $bytes))) (if (local.get $e) (then (drop (call $end (local.get $f))) (return (i32.add (i32.const 100) (local.get $e)))))
    (local.set $e (call $end (local.get $f))) (if (local.get $e) (then (return (i32.add (i32.const 200) (local.get $e))))) (i32.const 0))
  ;; the loop to compare with
  (func (export "spin") (param $n i32) (result i32) (local $x i32) (loop $l (local.set $x (i32.add (i32.mul (local.get $x) (i32.const 31)) (local.get $n))) (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1))))) (local.get $x)))
