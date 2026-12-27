;; types of values that look like instructions
(module
  (type $a (func (param i32))) (type $b (func (param i64))) (type $c (func (param f32))) (type $loop (func)) (elem declare func $x) (func $x (type $loop)) (func (export "attack") (local (ref null $loop) (ref null $c)) (loop $l (drop (select (result (ref null $loop)) (ref.null $loop) (local.get 0) (i32.const 1))) (block (result (ref null $loop)) (local.get 0)) (drop) (drop (block (result (ref $loop)) (ref.func $x))) (br $l))))
