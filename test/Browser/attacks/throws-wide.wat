;; The widest exception that is taken, kept in as many variables as there may be calls
(module
  (tag $t (param v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128 v128))
  (func $keep (export "attack") (local v128 exnref)
    (block $h (result exnref) (try_table (catch_all_ref $h) (throw $t (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0) (local.get 0))) (unreachable))
    (local.set 1) (call $keep) (drop (local.get 1))))
