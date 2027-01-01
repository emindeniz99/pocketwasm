;; what takes as long as an array is long
(module
  (type $a (array (mut i8)))
  (func (export "refused") (loop $l (array.fill $a (ref.null $a) (i32.const 0) (i32.const 7) (i32.const 100000000)) (br $l))))
