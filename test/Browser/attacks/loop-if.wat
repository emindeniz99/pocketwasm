;; the way back stands in an if
(module
  (func (export "attack") (local i32) (loop $l (local.set 0 (i32.add (local.get 0) (i32.const 1))) (if (local.get 0) (then (br $l)) (else (br $l))))))
