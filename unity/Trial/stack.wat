(module
  (import "game" "again" (func $again (param i32) (result i32)))
  ;; Into C# and back, and counts how often.
  (func (export "callbacks") (param i32) (result i32)
    (if (result i32) (local.get 0)
      (then (i32.add (call $again (i32.sub (local.get 0) (i32.const 1))) (i32.const 1)))
      (else (i32.const 0))))
  (func $deep (export "deep") (param i32) (result i32)
    (if (result i32) (local.get 0)
      ;; Not a sum: clang would make a loop of that.
      (then (i32.xor (i32.mul (call $deep (i32.sub (local.get 0) (i32.const 1))) (i32.const 31)) (local.get 0)))
      (else (i32.const 0)))))
