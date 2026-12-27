;; table.grow by nothing, which copies the table in Safari
(module
  (table 100000 funcref) (func (export "attack") (loop $l (drop (table.grow (ref.null func) (i32.const 0))) (br $l))))
