;; the start function never ends
(module
  (func $s (loop $l (br $l))) (start $s) (func (export "attack")))
