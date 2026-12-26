;; Takes the box of lends.wat, shows it to C# as something that is only lent, and lets it go.
(component
  (import "lender" (instance $l (export "box" (type $box (sub resource))) (export "make" (func (param "at" u32) (result (own $box))))))
  (alias export $l "box" (type $box))
  (import "show-box" (func $show (param "it" (borrow $box))))
  (core func $make (canon lower (func $l "make"))) (core func $show (canon lower (func $show))) (core func $drop (canon resource.drop $box))
  (core module $M (import "" "make" (func $make (param i32) (result i32))) (import "" "show" (func $show (param i32))) (import "" "drop" (func $drop (param i32)))
    (func (export "go") (local i32) (local.set 0 (call $make (i32.const 128))) (call $show (local.get 0)) (call $drop (local.get 0))))
  (core instance $i (instantiate $M (with "" (instance (export "make" (func $make)) (export "show" (func $show)) (export "drop" (func $drop))))))
  (func (export "go") (canon lift (core func $i "go"))))
