;; It believes that a function of the plugin things.wat gives nothing.
(component
  (import "test:plugin/things@1.0.0" (instance $things (export "gone" (func))))
  (core func $gone (canon lower (func $things "gone")))
  (core module $M (import "" "gone" (func $gone)) (func (export "go") (call $gone)))
  (core instance $m (instantiate $M (with "" (instance (export "gone" (func $gone))))))
  (func (export "go") (canon lift (core func $m "go"))))
