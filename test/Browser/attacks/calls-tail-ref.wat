;; the same through a reference
(module
  (type $t (func)) (elem declare func $a) (func $a (type $t) (return_call_ref $t (ref.func $a))) (func (export "attack") (call $a)))
