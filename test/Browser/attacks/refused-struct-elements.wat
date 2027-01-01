;; objects in a segment of elements
(module
  (type $s (struct (field (mut i32))))
  (elem $e (ref $s) (item (struct.new $s (i32.const 1))) (item (struct.new_default $s)))
  (func (export "refused")))
