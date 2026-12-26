;; a table of another module
(module
  (import "a" "t" (table 1 funcref)) (func (export "refused")))
