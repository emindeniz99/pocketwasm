;; Two functions of the game with a stream of streams, which C# has no words for. One is called as it is and one with the option async. Both are traps, and only when somebody calls them.
(component
  (type $inner (stream u8)) (type $outer (stream $inner))
  (import "plain" (func $plain (param "x" $outer)))
  (import "slow" (func $slow async (param "x" $outer)))
  (core func $new (canon stream.new $outer))
  (core func $plain (canon lower (func $plain))) (core func $slow (canon lower (func $slow) async))
  (core module $M
    (import "" "new" (func $new (result i64))) (import "" "plain" (func $plain (param i32))) (import "" "slow" (func $slow (param i32) (result i32)))
    (func (export "neither") (result i32) (i32.const 7))
    (func (export "plain") (result i32) (call $plain (i32.wrap_i64 (call $new))) (i32.const 7))
    (func (export "slow") (result i32) (call $slow (i32.wrap_i64 (call $new)))))
  (core instance $m (instantiate $M (with "" (instance (export "new" (func $new)) (export "plain" (func $plain)) (export "slow" (func $slow))))))
  (func (export "neither") (result u32) (canon lift (core func $m "neither")))
  (func (export "plain") (result u32) (canon lift (core func $m "plain")))
  (func (export "slow") async (result u32) (canon lift (core func $m "slow"))))
