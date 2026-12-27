;; the same through a table
(module
  (type $t (func (param i32))) (table funcref (elem $f)) (func $f (type $t) (if (local.get 0) (then (call_indirect (type $t) (i32.sub (local.get 0) (i32.const 1)) (i32.const 0)) (call_indirect (type $t) (i32.sub (local.get 0) (i32.const 1)) (i32.const 0))))) (func (export "attack") (call $f (i32.const 60))))
