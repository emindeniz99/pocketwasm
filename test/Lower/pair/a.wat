;; One of two modules that belong together: it throws, and makes objects. wasm-merge makes one of them before tools/lower.
(module (tag $e (export "e") (param i32)) (type $box (struct (field i32)))
 (func $check (export "check") (param i32) (result i32) (if (i32.lt_s (local.get 0) (i32.const 0)) (then (throw $e (local.get 0)))) (local.get 0))
 (func (export "make") (param i32) (result (ref $box)) (struct.new $box (local.get 0))))
