;; an exception with a vector, which takes a browser eight times as much as a number of 32 bits
(module
  (tag $t (param i32 v128))
  (func (export "refused") (local v128) (throw $t (i32.const 1) (local.get 0))))
