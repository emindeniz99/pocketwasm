;; Four numbers at a time: run.sh translates it.
(module
  (memory (export "memory") 1)
  (data (i32.const 0) "\01\00\00\00\02\00\00\00\03\00\00\00\04\00\00\00\05\00\00\00\06\00\00\00\07\00\00\00\08\00\00\00")
  (func (export "dot") (param $times i32) (result i32) (local $v v128)
    (local.set $v (i32x4.mul (v128.load (i32.const 0)) (i32x4.mul (v128.load (i32.const 16)) (i32x4.splat (local.get $times)))))
    (i32.add (i32.add (i32x4.extract_lane 0 (local.get $v)) (i32x4.extract_lane 1 (local.get $v))) (i32.add (i32x4.extract_lane 2 (local.get $v)) (i32x4.extract_lane 3 (local.get $v)))))
  ;; Relaxed: which of two results a machine gives is its own choice, and here both are the same.
  (func (export "relaxed") (result i32)
    (i32.trunc_f32_s (f32x4.extract_lane 2 (f32x4.relaxed_madd (v128.const f32x4 1 2 3 4) (v128.const f32x4 5 6 7 8) (v128.const f32x4 1 1 1 1))))))
