;; the type of a function has another one beside it
(module
  (rec (type $f (func)) (type $g (func (param i32)))) (func (export "refused") (type $f)))
