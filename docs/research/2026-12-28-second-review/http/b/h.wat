(module
  (func (export "inc") (param i32) (result i32) (i32.add (local.get 0) (i32.const 7)))
  (func (export "dbl") (param i32) (result i32) (i32.mul (local.get 0) (i32.const 2))))
