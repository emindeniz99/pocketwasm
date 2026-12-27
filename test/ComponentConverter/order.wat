;; The function that the game calls has no memory, so the first one is that of the function of the game: there a game that knows the functions finds the place that it gets.
(component
  (import "test:game/log@1.0.0" (instance $log (export "log" (func (param "text" string)))))
  (core module $Other (memory (export "m") 1) (data (i32.const 8) "wrong") (func (export "f") (result i32) (i32.load8_u (i32.const 8))))
  (core instance $other (instantiate $Other))
  (core module $Memory (memory (export "m") 1) (data (i32.const 8) "right"))
  (core instance $mem (instantiate $Memory))
  (core func $log (canon lower (func $log "log") (memory (core memory $mem "m"))))
  ;; something that is written before the function of the game
  (type $thing (resource (rep i32))) (core func $new (canon resource.new $thing)) (core func $drop (canon resource.drop $thing))
  (core module $M (import "" "new" (func $new (param i32) (result i32))) (import "" "drop" (func $drop (param i32))) (import "" "other" (func $other (result i32))) (import "" "log" (func $log (param i32 i32)))
    (func (export "go") (result i32) (call $drop (call $new (i32.const 1))) (call $other) (call $log (i32.const 8) (i32.const 5))))
  (core instance $i (instantiate $M (with "" (instance (export "new" (func $new)) (export "drop" (func $drop)) (export "other" (func $other "f")) (export "log" (func $log))))))
  (func (export "go") (result u32) (canon lift (core func $i "go"))))
