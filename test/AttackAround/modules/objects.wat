;; A segment whose elements are objects: each time that a state brings it back, they are made anew.
(module
  (type $box (struct (field i32)))
  (type $list (array (mut (ref null $box))))
  (global $count (mut i32) (i32.const 0))
  (elem $boxes (ref null $box) (item (struct.new $box (i32.const 5))) (item (struct.new $box (i32.const 6))))
  (func (export "first") (result i32) (struct.get $box 0 (array.get $list (array.new_elem $list $boxes (i32.const 0) (i32.const 2)) (i32.const 0))))
  (func (export "drop") (elem.drop $boxes))
  (func (export "forever") (loop $l (global.set $count (i32.add (global.get $count) (i32.const 1))) (br $l))))
