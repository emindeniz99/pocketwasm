;; an exception that is thrown again and again
(module
  (tag $x) (func (export "attack") (local exnref) (block $b (result exnref) (try_table (catch_all_ref $b) (throw $x)) (unreachable)) (local.set 0) (loop $l (block $c (result exnref) (try_table (catch_all_ref $c) (throw_ref (local.get 0))) (unreachable)) (local.set 0) (br $l))))
