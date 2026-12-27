;; memory.grow by nothing
(module
  (memory 1) (func (export "attack") (loop $l (drop (memory.grow (i32.const 0))) (br $l))))
