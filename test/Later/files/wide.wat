;; Addresses of 64 bits: run.sh translates it.
(module
  (memory (export "memory") i64 1 8)
  (func (export "keep") (param $x i32) (result i32)
    (drop (memory.grow (i64.const 2)))
    (i32.store offset=4 (i64.const 131072) (local.get $x))
    (i32.add (i32.load (i64.const 131076)) (i32.wrap_i64 (memory.size)))))
