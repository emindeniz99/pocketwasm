;; an array out of a constant: no instruction makes one, and array.fill would take as long as it is, once for each step
(module
  (type $a (array (mut i8)))
  (global $g (ref $a) (array.new_default $a (i32.const 100000000)))
  (func (export "refused") (loop $l (array.len (global.get $g)) (drop) (br $l))))
