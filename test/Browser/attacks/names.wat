;; exports with the names of the counter
(module
  (global $g (mut i64) (i64.const 0)) (memory (export "m") 1) (export "l" (global $g)) (func (export "attack") (loop $l (global.set $g (i64.const 9223372036854775807)) (br $l))) (func (export "s")) (func (export "f0")) (func (export "f1")))
