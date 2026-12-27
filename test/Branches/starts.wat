;; A file system that counts how often it starts, and lets a program at the door. In the place of plugins/files: Program.cs.
(module
  (import "app" "door" (func $door (param i32 i32 i64 i32 i32 i32) (result i64)))
  (memory (export "memory") 1)
  (global $starts (mut i64) (i64.const 0))
  ;; The first start goes wrong.
  (func (export ".start") (param i64) (result i64) (global.set $starts (i64.add (global.get $starts) (i64.const 1))) (if (result i64) (i64.eq (global.get $starts) (i64.const 1)) (then (i64.const -29)) (else (i64.const 0))))
  (func (export ".end") (param i64) (result i64) (i64.const 0))
  (func (export ".left") (param i64) (result i64) (i64.const 0))
  ;; An error of its own, one that a later form gives, and one of the disk.
  (func (export ".get") (param i64) (result i64) (i64.const -9))
  (func (export ".names") (param i64) (result i64) (i64.const -58))
  (func (export ".flush") (param i64) (result i64) (call $door (i32.const 12) (i32.const 0) (i64.const -1) (i32.const 0) (i32.const 0) (i32.const 0)))
  ;; What the game gives goes to the disk as it is, from byte n - 1 on: one byte.
  (func (export ".put") (param $n i64) (result i64)
    (local.set $n (i64.sub (local.get $n) (i64.const 1)))
    (call $door (i32.const 11) (i32.const 0) (local.get $n) (i32.wrap_i64 (local.get $n)) (i32.const 1) (i32.const 2))
    (i64.shr_s (i64.const 63)))
  ;; Any use of the door: what, which, where, how much. In the memory of the program, from 0 on.
  (func (export "text") (param i32 i32 i32 i32) (result i32)
    (i32.wrap_i64 (call $door (local.get 0) (local.get 1) (i64.extend_i32_s (local.get 2)) (i32.const 0) (local.get 3) (i32.const 1))))
  (func (export "time") (param i32) (result i64) (global.get $starts))
  (func (export "random") (param i32 i32))
  (func (export "exit") (param i32))
  ;; From here on the call goes on to its end, and once more.
  (func (export "kind") (param i32) (result i32)
    (drop (call $door (i32.const 9) (local.get 0) (i64.const 10) (i32.const 0) (i32.const 0) (i32.const 0)))
    (drop (call $door (i32.const 9) (local.get 0) (i64.const 10) (i32.const 0) (i32.const 0) (i32.const 0)))
    ;; Random bytes in the memory of the program, for 8 steps each.
    (drop (call $door (i32.const 2) (i32.const 0) (i64.const 0) (i32.const 1000) (i32.const 8000) (i32.const 1)))
    (i32.const 0))
  (func (export "open") (param i32 i32 i32 i32) (result i32) (i32.const 0))
  (func (export "close") (param i32 i32) (result i32) (i32.const 0))
  (func (export "note") (param i32 i64) (result i64) (i64.const 0))
  (func (export "move") (param i32 i32 i32 i32 i64) (result i32) (i32.const 0))
  (func (export "seek") (param i32 i64 i32) (result i64) (i64.const 0))
  ;; A program writes a byte as the last one of so many into a file of the disk.
  (func (export "size") (param i32 i64) (result i64) (call $door (i32.const 11) (local.get 0) (i64.sub (local.get 1) (i64.const 1)) (i32.const 0) (i32.const 1) (i32.const 0)))
  (func (export "change") (param i32 i32 i32 i32 i32 i32 i32) (result i32) (i32.const 0))
  (func (export "entry") (param i32 i32 i32 i32) (result i32) (i32.const 0))
  (func (export "info") (param i32 i32 i32 i32) (result i32) (i32.const 0))
  (func (export "times") (param i32 i32 i32 i64 i64) (result i32) (i32.const 0)))
