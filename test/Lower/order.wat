;; Many tables that tail calls go through in a circle: run.sh makes the file twice, and both have to be the same.
(module
  (type $f (func (param i32) (result i32)))
  (table $a 1 funcref) (table $b 1 funcref) (table $c 1 funcref) (table $d 1 funcref) (table $e 1 funcref) (table $g 1 funcref)
  (elem (table $a) (i32.const 0) func $fa) (elem (table $b) (i32.const 0) func $fb) (elem (table $c) (i32.const 0) func $fc)
  (elem (table $d) (i32.const 0) func $fd) (elem (table $e) (i32.const 0) func $fe) (elem (table $g) (i32.const 0) func $fg)
  (func $fa (type $f) (return_call_indirect $b (type $f) (local.get 0) (i32.const 0)))
  (func $fb (type $f) (return_call_indirect $c (type $f) (local.get 0) (i32.const 0)))
  (func $fc (type $f) (return_call_indirect $d (type $f) (local.get 0) (i32.const 0)))
  (func $fd (type $f) (return_call_indirect $e (type $f) (local.get 0) (i32.const 0)))
  (func $fe (type $f) (return_call_indirect $g (type $f) (local.get 0) (i32.const 0)))
  (func $fg (type $f) (if (result i32) (local.get 0) (then (return_call_indirect $a (type $f) (i32.sub (local.get 0) (i32.const 1)) (i32.const 0))) (else (i32.const 7))))
  (func (export "f") (type $f) (call $fa (local.get 0))))
