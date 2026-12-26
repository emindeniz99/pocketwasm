;; functions that hand on to each other
(module
  (func $a (return_call $b)) (func $b (return_call $a)) (func (export "attack") (return_call $a)))
