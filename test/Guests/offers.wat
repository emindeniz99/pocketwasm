;; A guest whose functions for C# lie about places, lengths and cases. how says which lie it is; Offered.cs says how each one ends.
(module
  (import "game" "again" (func $again (param i32) (result i32)))
  (memory (export "memory") 3 4)
  (data (i32.const 100) "text")
  (data (i32.const 200) "\64\00\00\00\04\00\00\00")     ;; the 4 bytes at 100
  (data (i32.const 208) "\f8\ff\ff\ff\04\00\00\00")     ;; 4 bytes behind the memory
  (data (i32.const 216) "\00\00\00\00\ff\ff\ff\ff")     ;; 4 GB
  (data (i32.const 224) "\00\00\00\00\a0\86\01\00")     ;; 100,000 bytes
  (data (i32.const 232) "\e8\03\00\00\40\1f\00\00")     ;; 8,000 lists from 1,000 on
  (data (i32.const 240) "\00\00\00\00\00\00\00\40")     ;; 2^30 lists
  (data (i32.const 248) "\02")                         ;; a third case of two
  (global $how (mut i32) (i32.const 0))
  (func (export "how") (param i32) (global.set $how (local.get 0)))
  (func (export "cabi_realloc") (param i32 i32 i32 i32) (result i32)
    (if (i32.eq (global.get $how) (i32.const 4)) (then (return (i32.const -16))))
    (if (i32.eq (global.get $how) (i32.const 5)) (then (drop (call $again (i32.const 1)))))
    (i32.const 100000))
  (func (export "guest:echo/echo#text") (param i32 i32) (result i32)
    (if (i32.eq (global.get $how) (i32.const 1)) (then (return (i32.const -8))))
    (if (i32.eq (global.get $how) (i32.const 2)) (then (return (i32.const 208))))
    (if (i32.eq (global.get $how) (i32.const 3)) (then (return (i32.const 216))))
    (if (i32.eq (global.get $how) (i32.const 8)) (then (return (i32.const 224))))
    (if (i32.eq (global.get $how) (i32.const 7)) (then (drop (call $again (i32.const 1)))))
    (i32.const 200))
  (func (export "cabi_post_guest:echo/echo#text") (param i32)
    (if (i32.eq (global.get $how) (i32.const 6)) (then unreachable)))
  ;; in the world, and in no interface
  (func (export "shout-it") (param i32 i32) (result i32) (i32.const 200))
  (func (export "cabi_post_shout-it") (param i32) (global.set $how (i32.const 9)))
  (func (export "how-now") (result i32) (global.get $how))
  (func (export "guest:echo/echo#u8") (param i32) (result i32)
    (if (i32.eq (global.get $how) (i32.const 8)) (then (drop (call $again (i32.const 2))) (return (i32.const 9))))
    (local.get 0))
  (func (export "guest:echo/echo#rarity") (param i32) (result i32) (i32.const 3))
  (func (export "guest:echo/echo#maybe") (param i32 i32) (result i32) (i32.const 248))
  (func (export "guest:echo/echo#pay") (param f64) (result i32) (i32.const 248))
  ;; Each of the lists lies in the same 64 KB.
  (func (export "guest:echo/echo#lists") (param i32 i32) (result i32) (local $i i32)
    (if (i32.eq (global.get $how) (i32.const 1)) (then (return (i32.const 240))))
    (loop $next
      (i32.store offset=1004 (i32.mul (local.get $i) (i32.const 8)) (i32.const 16000))
      (br_if $next (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 8000))))
    (i32.const 232))
  (func (export "liar:echo/wrong@1.0.0#number") (param i64) (result i32) (i32.const 1)))
