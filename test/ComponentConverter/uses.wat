;; An interface of the game uses a resource of a plugin. It stays the plugin's: the game hears nothing of its end. And two functions that the game cannot have, a stream of streams there and one here, which nobody calls.
(component
  (type $u8s (stream u8)) (type $streams (stream $u8s))
  (import "test:plugin/things@1.0.0" (instance $things (export "thing" (type $thing (sub resource))) (export "make" (func (result (own $thing)))) (export "gone" (func (result u32)))))
  (alias export $things "thing" (type $thing))
  (import "test:game/shop@1.0.0" (instance $shop
    (alias outer 1 $thing (type $t)) (alias outer 1 $streams (type $s)) (export "thing" (type (eq $t)))
    (export "price" (func (result u32))) (export "strange" (func (result $s)))))
  (alias export $shop "thing" (type $same))
  (core func $drop (canon resource.drop $same)) (core func $make (canon lower (func $things "make"))) (core func $gone (canon lower (func $things "gone"))) (core func $price (canon lower (func $shop "price"))) (core func $strange (canon lower (func $shop "strange")))
  (core module $M (import "" "drop" (func $drop (param i32))) (import "" "make" (func $make (result i32))) (import "" "gone" (func $gone (result i32))) (import "" "price" (func $price (result i32))) (import "" "strange" (func $strange (result i32)))
    (func (export "go") (result i32) (call $drop (call $make)) (i32.add (i32.mul (call $gone) (i32.const 100)) (call $price)))
    (func (export "ask") (result i32) (call $strange)))
  (core instance $m (instantiate $M (with "" (instance (export "drop" (func $drop)) (export "make" (func $make)) (export "gone" (func $gone)) (export "price" (func $price)) (export "strange" (func $strange))))))
  (func (export "go") (result u32) (canon lift (core func $m "go")))
  (func (export "ask") (result u32) (canon lift (core func $m "ask")))
  (func (export "strange") (result $streams) (canon lift (core func $m "ask"))))
