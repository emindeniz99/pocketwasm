;; A component that asks whether the app has gift, and calls it when it has. For Host.cs.
(component
  (import "test:old/game@1.0.0" (instance $g (export "HAS-gift" (func (result bool))) (export "gift" (func (param "count" u32)))))
  (core func $has (canon lower (func $g "HAS-gift")))
  (core func $gift (canon lower (func $g "gift")))
  (core module $M (import "" "has" (func $has (result i32))) (import "" "gift" (func $gift (param i32)))
    (func (export "play") (result i32) (if (call $has) (then (call $gift (i32.const 5)))) (call $has)))
  (core instance $m (instantiate $M (with "" (instance (export "has" (func $has)) (export "gift" (func $gift))))))
  (func (export "play") (result bool) (canon lift (core func $m "play"))))
