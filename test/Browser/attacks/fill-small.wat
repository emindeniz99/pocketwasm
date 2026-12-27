;; a function so small that it is free fills the memory
(module
  (memory 100) (func $f (memory.fill (i32.const 0) (i32.const 1) (i32.const 6553600))) (func (export "attack") (loop $l (call $f) (br $l))))
