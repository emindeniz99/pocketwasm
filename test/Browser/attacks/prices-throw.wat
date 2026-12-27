;; As prices.wat. Twice, for throw and throw_ref.
(module
  (tag $t)
  (func (export "costs-300-throw") (block (try_table (catch_all 0) (throw $t))))
  (func (export "costs-600-throw-ref") (block (try_table (catch_all 0) (throw_ref (block (result exnref) (try_table (catch_all_ref 0) (throw $t)) (unreachable)))))))
