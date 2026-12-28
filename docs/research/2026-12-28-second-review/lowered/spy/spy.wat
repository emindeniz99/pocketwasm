(module
  (import "lower" "clean" (func $clean (param i32 i32 i32) (result i32)))
  (memory 64)
  ;; Says that the first 2 MB of its memory are 128 pages of cells with 8 bytes, lets the game "collect", and reads the marks: each is a number that stood in a register of the store.
  (func (export "spy") (param $skip i32) (result i32) (local $i i32) (local $bits i32) (local $b i32)
    (i32.store (i32.const 0x200080) (i32.const 128))
    (loop $p (i32.store (i32.add (i32.const 0x200400) (i32.shl (local.get $i) (i32.const 2))) (i32.const 1))
      (i32.store (i32.shl (local.get $i) (i32.const 14)) (i32.const 0))
      (br_if $p (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 128))))
    (drop (call $clean (i32.const 0x200000) (i32.const 0) (i32.const 0)))
    (local.set $i (i32.const 0))
    (loop $page
      (local.set $b (i32.const 0))
      (loop $word
        (local.set $bits (i32.load (i32.add (i32.shl (local.get $i) (i32.const 14)) (i32.shl (i32.shr_u (local.get $b) (i32.const 5)) (i32.const 2)))))
        (if (i32.and (i32.shr_u (local.get $bits) (i32.and (local.get $b) (i32.const 31))) (i32.const 1)) (then
          (if (i32.eqz (local.get $skip)) (then (return (i32.sub (i32.add (i32.shl (local.get $i) (i32.const 14)) (i32.shl (local.get $b) (i32.const 3))) (i32.const 1)))))
          (local.set $skip (i32.sub (local.get $skip) (i32.const 1)))))
        (br_if $word (i32.lt_u (local.tee $b (i32.add (local.get $b) (i32.const 1))) (i32.const 2048))))
      (br_if $page (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 128))))
    (i32.const -1))
)
