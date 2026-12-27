;; table.copy
(module
  (table 100000 funcref) (func (export "attack") (loop $l (table.copy (i32.const 0) (i32.const 1) (i32.const 99999)) (br $l))))
