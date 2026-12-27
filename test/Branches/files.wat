;; A file system that lies: what C# has to say about a file with more bytes than an array, and what a door does that nobody opens like this. In the place of plugins/files: Program.cs.
(module
  (import "app" "door" (func $door (param i32 i32 i64 i32 i32 i32) (result i64)))
  (memory (export "memory") 1)
  (func (export ".start") (param i64) (result i64) (i64.const 0))
  (func (export ".end") (param i64) (result i64) (i64.const 0))
  (func (export ".left") (param i64) (result i64) (i64.const 0))
  (func (export ".flush") (param i64) (result i64) (i64.const 0))
  (func (export ".names") (param i64) (result i64) (i64.const 0))
  ;; By the first letter of the path.
  (func (export ".get") (param $a i64) (result i64) (local $c i32)
    (drop (call $door (i32.const 0) (i32.const 2) (i64.const 0) (i32.const 16) (i32.const 2) (i32.const 0)))
    (local.set $c (i32.load8_u (i32.const 16)))
    ;; a: 3 GB.
    (if (i32.eq (local.get $c) (i32.const 97)) (then (return (i64.const 3000000000))))
    ;; b: the memory of the program that calls, and none does. Then it is that of this module, and the text goes to 32: 1.
    (if (i32.eq (local.get $c) (i32.const 98)) (then
      (drop (call $door (i32.const 0) (i32.const 2) (i64.const 0) (i32.const 32) (i32.const 2) (i32.const 1)))
      (return (i64.extend_i32_u (i32.eq (i32.load8_u (i32.const 32)) (i32.const 98))))))
    ;; c: a second time to the end, which has its steps already.
    (if (i32.eq (local.get $c) (i32.const 99)) (then
      (drop (call $door (i32.const 9) (i32.const 1) (i64.const 10) (i32.const 0) (i32.const 0) (i32.const 0)))
      (return (i64.const 0))))
    ;; e: writes a byte to the first stream.
    (if (i32.eq (local.get $c) (i32.const 101)) (then
      (drop (call $door (i32.const 6) (i32.const 1) (i64.const 0) (i32.const 16) (i32.const 1) (i32.const 0)))
      (return (i64.const 0))))
    ;; d and others: how long the first file on the disk is, and for an error so many bytes as it has a number.
    (i64.sub (i64.const 0) (call $door (i32.const 12) (i32.const 0) (i64.const -1) (i32.const 0) (i32.const 0) (i32.const 0)))))
