;; The lanes of a shuffle stand in the register code as they are. Whatever they are, nothing may take them for an instruction: here for a jump to a return, which the lanes 12 0 0 0 and the place of the return behind them look like.
(module
  (func (export "jump") (param i32) (result i64)
    (if (local.get 0) (then (return (i64.const 5))))
    (i64x2.extract_lane 0 (i8x16.shuffle 12 0 0 0 1 0 0 0 0 0 0 0 0 0 0 0 (v128.const i8x16 10 11 12 13 14 15 16 17 18 19 20 21 22 23 24 25) (v128.const i32x4 0 0 0 0))))
  (func (export "jump2") (param i32) (result i64)
    (if (local.get 0) (then (return (i64.const 5))))
    (i64x2.extract_lane 0 (i8x16.shuffle 12 0 0 0 2 0 0 0 0 0 0 0 0 0 0 0 (v128.const i8x16 10 11 12 13 14 15 16 17 18 19 20 21 22 23 24 25) (v128.const i32x4 0 0 0 0))))
  (func (export "jump3") (param i32) (result i64)
    (if (local.get 0) (then (return (i64.const 5))))
    (i64x2.extract_lane 0 (i8x16.shuffle 12 0 0 0 3 0 0 0 0 0 0 0 0 0 0 0 (v128.const i8x16 10 11 12 13 14 15 16 17 18 19 20 21 22 23 24 25) (v128.const i32x4 0 0 0 0)))))
(assert_return (invoke "jump" (i32.const 0)) (i64.const 0x0A0A0A0B0A0A0A16))
(assert_return (invoke "jump2" (i32.const 0)) (i64.const 0x0A0A0A0C0A0A0A16))
(assert_return (invoke "jump3" (i32.const 0)) (i64.const 0x0A0A0A0D0A0A0A16))
