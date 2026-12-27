;; no attack: a function of C# with several results, and one with many arguments
(module
  (import "a" "four" (func $four (result i32 i64 f32 f64))) (import "a" "many" (func $many (param i32 i64 f32 f64 i32 i64 f32 f64 i32 i32)))
  (func (export "takes") (param i32) (result i32 i64 f32 f64) (call $many (local.get 0) (i64.const -2) (f32.const 3.5) (f64.const 4.5) (i32.const 5) (i64.const 6) (f32.const 7) (f64.const 8) (i32.const 9) (i32.const 10)) (call $four))
)
