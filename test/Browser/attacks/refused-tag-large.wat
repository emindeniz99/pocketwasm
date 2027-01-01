;; an exception with so many values that those in the variables of functions fill a page: 16 vectors in each were 122 MB
(module
  (tag $t (param i64 i64 i64 i64 i64))
  (func (export "refused") (local i64) (throw $t (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0))))
