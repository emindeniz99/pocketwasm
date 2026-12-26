(component
  (import "i" (instance $i (export "secret" (func (result u32)))))
  (core func $g (canon lower (func $i "secret")))
  (func (export "read") (result u32) (canon lift (core func $g))))
