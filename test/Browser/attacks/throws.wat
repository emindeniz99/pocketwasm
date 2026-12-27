;; an exception closes the loop
(module
  (tag $x) (func $f (throw $x)) (func (export "attack") (loop $l (block $b (try_table (catch $x $b) (call $f))) (br $l))))
