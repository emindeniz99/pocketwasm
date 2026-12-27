;; code that never runs lies before the loop
(module
  (func (export "attack") (block $b (br $b) (loop $x (br $x)) (unreachable)) (loop $l (br $l))))
