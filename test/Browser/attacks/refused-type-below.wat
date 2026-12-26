;; the type of a function is part of another one
(module
  (type $f (sub (func))) (type $g (sub final $f (func))) (func (export "refused") (type $g)))
