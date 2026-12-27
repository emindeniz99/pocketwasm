;; br_on_cast closes it
(module
  (func (export "attack") (loop $l (drop (block $b (result (ref i31)) (drop (br_on_cast $b anyref (ref i31) (ref.i31 (i32.const 1)))) (br $l))) (br $l))))
