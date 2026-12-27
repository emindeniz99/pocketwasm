;; memory.copy
(module
  (memory 100) (func (export "attack") (loop $l (memory.copy (i32.const 0) (i32.const 1) (i32.const 6553599)) (br $l))))
