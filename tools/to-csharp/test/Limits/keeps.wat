;; Its memory is exported, its table is not, and nothing here makes the memory grow. But C# can hand over a function of another module that does: grows.wat.
(module (type $f (func)) (memory (export "memory") 1 10) (table $t 1 funcref)
  (func (export "set") (param funcref) (table.set $t (i32.const 0) (local.get 0)))
  (func (export "f") (result i32) (i32.store (i32.const 0) (i32.const 1)) (call_indirect (type $f) (i32.const 0)) (i32.store (i32.const 8) (i32.const 55)) (i32.load (i32.const 65536)))
  (func (export "at8") (result i32) (i32.load (i32.const 8))))
