;; A variable that holds a function of one type, and functions of two.
(module
  (type $i (func (param i32) (result i32))) (type $l (func (param i64 i64 i64) (result i64)))
  (global $g (export "g") (mut (ref null $i)) (ref.func $one)) (elem declare func $one $three)
  (table $t (export "t") 1 (ref null $i))
  (func $one (type $i) (i32.add (local.get 0) (i32.const 1)))
  (func $three (type $l) (i64.add (local.get 1) (local.get 2)))
  (func (export "call") (param i32) (result i32) (local i64 i64) (local.set 1 (i64.const 77)) (call_ref $i (local.get 0) (global.get $g))))
