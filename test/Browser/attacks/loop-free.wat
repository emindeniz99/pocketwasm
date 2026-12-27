;; a loop calls a function that costs nothing
(module
  (func $f (result i32) (i32.add (i32.add (i32.add (i32.add (i32.const 1) (i32.const 1)) (i32.add (i32.const 1) (i32.const 1))) (i32.add (i32.const 1) (i32.const 1))) (i32.add (i32.add (i32.const 1) (i32.const 1)) (i32.add (i32.const 1) (i32.const 1))))) (func (export "attack") (loop $l (drop (call $f)) (br $l))))
