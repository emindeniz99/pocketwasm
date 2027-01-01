;; each exception holds the one before, and the last one all of them
(module
  (tag $t (param exnref))
  (func (export "refused") (local $last exnref)
    (loop $l
      (block $h (result exnref exnref) (try_table (catch_ref $t $h) (throw $t (local.get $last))) (unreachable))
      (local.set $last) (drop) (br $l))))
