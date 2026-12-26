;; One component alone uses a resource of the game. Its handles are the numbers of the game's objects, and what the game only lent stays only lent.
(component
  (import "test:host/all@1.5.0" (instance $h
    (export "thing" (type $thing (sub resource)))
    (export "make" (func (param "n" u32) (result (own $thing))))
    (export "look" (func (param "it" (borrow $thing)) (result u32)))))
  (alias export $h "thing" (type $thing))
  (core func $look (canon lower (func $h "look")))
  (core func $drop (canon resource.drop $thing))
  (core module $m
    (import "" "look" (func $look (param i32) (result i32))) (import "" "drop" (func $drop (param i32)))
    (func (export "sees") (param i32) (result i32) (call $look (local.get 0)) (call $drop (local.get 0)))
    (func (export "gives") (param i32) (result i32) (local.get 0))
    (func (export "twice") (param i32) (result i32) (call $drop (local.get 0)) (call $drop (local.get 0)) (i32.const 0)))
  (core instance $i (instantiate $m (with "" (instance (export "look" (func $look)) (export "drop" (func $drop))))))
  (func (export "sees") (param "it" (borrow $thing)) (result u32) (canon lift (core func $i "sees")))
  (func (export "gives") (param "it" (borrow $thing)) (result (own $thing)) (canon lift (core func $i "gives")))
  (func (export "back") (param "it" (own $thing)) (result (own $thing)) (canon lift (core func $i "gives")))
  (func (export "twice") (param "it" (own $thing)) (result u32) (canon lift (core func $i "twice"))))
