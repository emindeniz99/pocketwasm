;; labels of clauses that look like instructions
(module
  (tag $a) (tag $b (param i32)) (tag $c) (tag $d) (func $f (param i32) (if (local.get 0) (then (throw $d)))) (func (export "attack") (loop $l (block $x (block $y (block $z (block $w (try_table (catch $a $x) (catch $c $y) (catch $d $w) (call $f (i32.const 1)))) (br $l)) (br $l)) (br $l)) (br $l))))
