;; a loop with parameters
(module
  (type $t (func (param i32 i64) (result i32 i64))) (func (export "attack") (local i32 i64) (i32.const 1) (i64.const 2) (loop $l (type $t) (local.set 1) (local.set 0) (local.get 0) (local.get 1) (br $l)) (drop) (drop)))
