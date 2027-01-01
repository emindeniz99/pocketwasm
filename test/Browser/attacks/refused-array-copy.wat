;; the same for two arrays
(module
  (type $a (array (mut i8)))
  (func (export "refused") (loop $l (array.copy $a $a (ref.null $a) (i32.const 0) (ref.null $a) (i32.const 0) (i32.const 100000000)) (br $l))))
