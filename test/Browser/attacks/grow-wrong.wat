;; numbers of pages that no memory has
(module
  (memory 1) (func (export "attack") (loop $l (drop (memory.grow (i32.const -1))) (drop (memory.grow (i32.const 65536))) (drop (memory.grow (i32.const 0x80000000))) (drop (memory.grow (i32.const 2))) (br $l))))
