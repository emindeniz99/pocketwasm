;; a function so small that it is free makes the memory larger
(module
  (memory 1) (func $g (drop (memory.grow (i32.const 1)))) (func (export "attack") (loop $l (call $g) (br $l))))
