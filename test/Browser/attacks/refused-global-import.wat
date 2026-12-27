;; a variable of another module
(module
  (import "a" "g" (global i32)) (func (export "refused")))
