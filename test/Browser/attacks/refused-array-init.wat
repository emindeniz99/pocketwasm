;; and for what fills an array out of a segment
(module
  (type $a (array (mut i8))) (data $d "abcd")
  (func (export "refused") (loop $l (array.init_data $a $d (ref.null $a) (i32.const 0) (i32.const 0) (i32.const 100000000)) (br $l))))
