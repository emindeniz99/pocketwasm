;; The widest exception that is taken, again and again, and a variable of the function keeps the last one
(module
  (tag $t (param v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128))
  (func (export "attack") (local v128 exnref)
    (loop $l
      (block $h (result exnref) (try_table (catch_all_ref $h) (throw $t (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0))) (unreachable))
      (local.set 1) (br $l))))
