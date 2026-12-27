;; What the sample of docs/browser.md calls: Enemies.cs. It calculates much, asks C# now and then, and says a text at the end. With 0 it does not end.
(module
  (import "game" "height" (func $height (param i32) (result i32)))
  (import "game" "say" (func $say (param i32 i32)))
  (memory (export "memory") 1 16)
  (func (export "think") (param $seed i32) (result i32) (local $i i32)
    (if (i32.eqz (local.get $seed)) (then (loop (br 0))))
    (loop
      (local.set $seed (i32.xor (i32.mul (local.get $seed) (i32.const 1103515245)) (i32.shr_u (local.get $seed) (i32.const 7))))
      (i32.store (i32.and (local.get $seed) (i32.const 0xFFF0)) (local.get $i))
      (if (i32.eqz (i32.rem_u (local.get $i) (i32.const 10000))) (then (local.set $seed (i32.add (local.get $seed) (call $height (local.get $i))))))
      (br_if 0 (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 200000))))
    (memory.init $text (i32.const 0) (i32.const 0) (i32.const 8))
    (call $say (i32.const 0) (i32.const 8))
    (local.get $seed))
  (data $text "I attack"))
