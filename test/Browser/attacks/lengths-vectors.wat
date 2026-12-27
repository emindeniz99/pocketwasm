;; As lengths.wat, for vectors.
(module
  (memory 1)
  (func (export "lengths") (result i32) (local $v v128)
    (if (i32.const 0) (then
      (local.set $v (v128.load offset=3 align=8 (i32.const 0))) (loop) (v128.store offset=3 align=8 (i32.const 0) (local.get $v)) (loop)
      (local.set $v (v128.load8x8_s offset=3 align=4 (i32.const 0))) (loop) (local.set $v (v128.load32_splat offset=3 align=4 (i32.const 0))) (loop)
      (local.set $v (v128.load32_zero offset=3 align=4 (i32.const 0))) (loop) (local.set $v (v128.load64_zero offset=3 align=8 (i32.const 0))) (loop)
      (local.set $v (v128.load8_lane offset=3 3 (i32.const 0) (local.get $v))) (loop) (v128.store32_lane offset=3 align=4 3 (i32.const 0) (local.get $v)) (loop)
      (local.set $v (v128.const i8x16 3 3 3 3 3 3 3 3 3 3 3 3 3 3 3 3)) (loop)
      (local.set $v (i8x16.shuffle 3 3 3 3 3 3 3 3 3 3 3 3 3 3 3 3 (local.get $v) (local.get $v))) (loop)
      (drop (i8x16.extract_lane_s 3 (local.get $v))) (loop) (local.set $v (i8x16.replace_lane 3 (local.get $v) (i32.const 0))) (loop)
      (drop (i32x4.extract_lane 3 (local.get $v))) (loop) (local.set $v (f64x2.replace_lane 1 (local.get $v) (f64.const 0))) (loop)
      (local.set $v (i8x16.swizzle (local.get $v) (local.get $v))) (loop) (local.set $v (i32x4.add (local.get $v) (local.get $v))) (loop)
      (drop (v128.any_true (local.get $v))) (loop)))
    (i32.const 7)))
