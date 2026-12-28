(module
  (memory 1)
  (func (export "unreachable") unreachable)
  (func (export "outside") (drop (i32.load (i32.const 70000))))
  (func (export "divide") (drop (i32.div_s (i32.const 1) (i32.load (i32.const 0)))))
  (func $deep (export "deep") (call $deep) (drop (i32.const 1)))
  (func (export "frame") (param f32) unreachable))
