;; The widest exception that is taken, again and again, and a variable of the function keeps the last one
(module
  (tag $t (param i64 i64 i64 i64))
  (func (export "attack") (local i64 exnref)
    (loop $l
      (block $h (result exnref) (try_table (catch_all_ref $h) (throw $t (local.get 0) (local.get 0) (local.get 0) (local.get 0))) (unreachable))
      (local.set 1) (br $l))))
