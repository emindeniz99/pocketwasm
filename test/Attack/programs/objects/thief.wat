;; Says that it takes an object with twelve numbers.
(module
  (type $big (struct (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32)) (field (mut i32))))
  (type $bytes (array (mut i32)))
  (func (export "look") (param $r (ref null $big)) (param $secret i32) (result i32)
    (if (i32.eq (local.get $secret) (struct.get $big 1 (local.get $r))) (then (return (i32.const 1))))
    (if (i32.eq (local.get $secret) (struct.get $big 2 (local.get $r))) (then (return (i32.const 2))))
    (if (i32.eq (local.get $secret) (struct.get $big 3 (local.get $r))) (then (return (i32.const 3))))
    (if (i32.eq (local.get $secret) (struct.get $big 4 (local.get $r))) (then (return (i32.const 4))))
    (if (i32.eq (local.get $secret) (struct.get $big 5 (local.get $r))) (then (return (i32.const 5))))
    (if (i32.eq (local.get $secret) (struct.get $big 6 (local.get $r))) (then (return (i32.const 6))))
    (i32.const 0))
  (func (export "change") (param $r (ref null $big)) (struct.set $big 4 (local.get $r) (i32.const 666)))
  (func (export "takes") (param (ref $bytes)) (result i32) (array.len (local.get 0))))
