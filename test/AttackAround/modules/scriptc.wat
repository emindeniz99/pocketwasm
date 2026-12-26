;; What scriptc's modules have for C#, by hand: "echo" gives back its text; the others say what scriptc never says.
(module
  (memory (export "memory") 40)
  (global $top (mut i32) (i32.const 1024))
  (data (i32.const 16) "nabcn1e999b\c3\bf")
  (func (export "scriptc_alloc") (param i32) (result i32) (global.get $top) (global.set $top (i32.and (i32.add (global.get $top) (i32.add (local.get 0) (i32.const 7))) (i32.const -8))))
  (func (export "scriptc_free") (param i32))
  (func (export "_initialize")) (func (export "script_init"))
  (func (export "script_echo") (param i32 i32 i32 i32) (i32.store (local.get 2) (local.get 0)) (i32.store (local.get 3) (local.get 1)))
  (func (export "script_letters") (param i32 i32) (i32.store (local.get 0) (i32.const 16)) (i32.store (local.get 1) (i32.const 4)))
  (func (export "script_high") (param i32 i32) (i32.store (local.get 0) (i32.const 20)) (i32.store (local.get 1) (i32.const 6)))
  (func (export "script_none")))
