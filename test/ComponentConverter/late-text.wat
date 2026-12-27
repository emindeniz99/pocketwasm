;; An async function whose text is gone when it goes on: no game can read it without ConvertedComponent.cs.
(component
  (core module $M (memory (export "m") 1))
  (core instance $m (instantiate $M))
  (core func $gives (canon task.return (result string) (memory (core memory $m "m"))))
  (core module $F (import "" "gives" (func $gives (param i32 i32))) (func (export "f") (call $gives (i32.const 0) (i32.const 1))))
  (core instance $i (instantiate $F (with "" (instance (export "gives" (func $gives))))))
  (func (export "f") async (result string) (canon lift (core func $i "f") async (memory (core memory $m "m")))))
