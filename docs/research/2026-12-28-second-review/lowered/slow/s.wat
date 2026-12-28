(module
  (import "lower" "clean" (func $clean (param i32 i32 i32) (result i32)))
  (memory 3900)
  ;; The heap's part at 0, pages from 0x200000 on: $pages pages of cells with 8 bytes, and one reference into each page among the "variables".
  (func (export "set") (param $pages i32) (local $i i32)
    (i32.store (i32.const 128) (local.get $pages))
    (loop $p
      (i32.store (i32.add (i32.const 0x200000) (i32.shl (local.get $i) (i32.const 14))) (i32.const 0))
      (i32.store (i32.add (i32.const 1024) (i32.shl (local.get $i) (i32.const 2))) (i32.const 1))
      (i32.store (i32.add (i32.const 0x104000) (i32.shl (local.get $i) (i32.const 2))) (i32.add (i32.const 0x2000ff) (i32.shl (local.get $i) (i32.const 14))))
      (br_if $p (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $pages)))))
  (func (export "collect") (param $pages i32) (param $times i32)
    (loop $again
      (drop (call $clean (i32.const 0) (i32.const 0x200000) (local.get $pages)))
      (br_if $again (local.tee $times (i32.sub (local.get $times) (i32.const 1))))))
  (func (export "spin") (param $n i32) (local $i i32)
    (loop $m (br_if $m (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $n)))))
)
