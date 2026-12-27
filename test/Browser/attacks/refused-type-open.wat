;; the type of a function may have others below it
(module
  (type $f (sub (func))) (func (export "refused") (type $f)))
