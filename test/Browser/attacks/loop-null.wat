;; br_on_null and br_on_non_null close it
(module
  (func $f) (elem declare func $f) (func (export "attack") (loop $l (drop (br_on_null $l (ref.null func)))) ) (func (export "attack2") (loop $l (result) (block $b (result (ref func)) (br_on_non_null $b (ref.func $f)) (br $l)) (drop) (br $l))))
