;; a loop that only br_table closes
(module
  (func (export "attack") (loop $l (block $b (br_table $l $b $l (i32.const 9))))))
