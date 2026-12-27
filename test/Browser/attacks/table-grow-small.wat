;; the same with two tables
(module
  (table $a 1 funcref) (table $b 1 externref) (func $g (drop (table.grow $b (ref.null extern) (i32.const 1000)))) (func (export "attack") (loop $l (call $g) (drop (table.grow $a (ref.null func) (i32.const 77))) (br $l))))
