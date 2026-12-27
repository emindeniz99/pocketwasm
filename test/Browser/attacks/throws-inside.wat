;; catch_all leads back to the loop itself
(module
  (tag $x) (func (export "attack") (loop $l (try_table (catch_all $l) (throw $x)))))
