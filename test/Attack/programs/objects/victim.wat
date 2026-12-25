;; A module that trusts nobody: it gives out an object with one number, and keeps a secret in another one.
(module
  (type $small (struct (field (mut i32))))
  (type $holder (struct (field (mut (ref null $small)))))
  (global $a (mut (ref null $holder)) (ref.null $holder)) (global $b (mut (ref null $small)) (ref.null $small))
  (func (export "make") (result anyref)
    (global.set $a (struct.new $holder (struct.new $small (i32.const 1))))
    (global.set $b (struct.new $small (i32.const 4242)))
    (struct.get $holder 0 (global.get $a)))
  (func (export "holder") (result anyref) (global.get $a))
  (func (export "secret") (result i32) (struct.get $small 0 (global.get $b))))
