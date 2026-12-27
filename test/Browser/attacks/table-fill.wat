;; table.fill
(module
  (table 100000 funcref) (func (export "attack") (loop $l (table.fill (i32.const 0) (ref.null func) (i32.const 100000)) (br $l))))
