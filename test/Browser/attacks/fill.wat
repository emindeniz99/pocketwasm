;; memory.fill for one instruction
(module
  (memory 100) (func (export "attack") (loop $l (memory.fill (i32.const 0) (i32.const 1) (i32.const 6553600)) (br $l))))
