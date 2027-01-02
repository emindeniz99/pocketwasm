;; A plugin of a later day asks for functions that this app has not: it gets -52 for each, and takes another way. A function without a result does nothing.
(module
  (import "app" "tomorrow" (func $tomorrow (param i32 i64) (result i32)))
  (import "app" "later" (func $later (result i64)))
  (import "app" "hint" (func $hint (param i32)))
  (import "http" "tomorrow" (func $request (param i32) (result i32)))
  (import "app" "kind" (func $kind (param i32) (result i32)))
  (func (export "tries") (result i64)
    (call $hint (i32.const 1))
    (i64.add
      (i64.add (i64.extend_i32_s (call $tomorrow (i32.const 1) (i64.const 2))) (call $later))
      (i64.extend_i32_s (call $request (i32.const 1)))))
  ;; One that is there answers with something else: 2 is a stream, 32 that a program may write to it.
  (func (export "asks") (param i32) (result i32) (call $kind (local.get 0))))
