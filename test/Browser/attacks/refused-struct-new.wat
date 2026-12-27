;; objects, which no browser limits
(module
  (type $s (struct (field (mut i32)))) (type $a (array (mut i8))) (type $r (array (mut funcref))) (data $d "abcd") (elem $e funcref (ref.null func)) (memory 1) (func (export "refused") (drop (struct.new $s (i32.const 1)))))
