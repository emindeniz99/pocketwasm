;; A plugin with a resource. gone says how many ended.
(component
  (core module $M (global $gone (mut i32) (i32.const 0))
    (func (export "end") (param i32) (global.set $gone (i32.add (global.get $gone) (local.get 0)))) (func (export "gone") (result i32) (global.get $gone)))
  (core instance $m (instantiate $M))
  (type $thing (resource (rep i32) (dtor (core func $m "end"))))
  (core func $new (canon resource.new $thing))
  (core module $N (import "" "new" (func $new (param i32) (result i32))) (func (export "make") (result i32) (call $new (i32.const 7))))
  (core instance $n (instantiate $N (with "" (instance (export "new" (func $new))))))
  (func $make (result (own $thing)) (canon lift (core func $n "make")))
  (func $gone (result u32) (canon lift (core func $m "gone")))
  (component $Shape
    (import "thing" (type $t (sub resource))) (import "make" (func $make (result (own $t)))) (import "gone" (func $gone (result u32)))
    (export $x "thing" (type $t)) (export "make" (func $make) (func (result (own $x)))) (export "gone" (func $gone)))
  (instance $i (instantiate $Shape (with "thing" (type $thing)) (with "make" (func $make)) (with "gone" (func $gone))))
  (export "test:plugin/things@1.0.0" (instance $i)))
