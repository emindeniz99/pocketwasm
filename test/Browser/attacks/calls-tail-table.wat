;; the same through a table
(module
  (type $t (func (param i32))) (table funcref (elem $a $b)) (func $a (type $t) (return_call_indirect (type $t) (local.get 0) (i32.const 1))) (func $b (type $t) (return_call_indirect (type $t) (local.get 0) (i32.const 0))) (func (export "attack") (call $a (i32.const 0))))
