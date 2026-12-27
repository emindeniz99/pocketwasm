;; data.drop, elem.drop and table.size
(module
  (memory 1) (table $t 5 funcref) (data $d "abc") (elem $e funcref (ref.null func)) (func (export "attack") (loop $l (data.drop $d) (elem.drop $e) (drop (table.size $t)) (drop (memory.size)) (br $l))))
