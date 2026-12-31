;; No event of build.mjs: what JZ calls before each function takes 3.5 million steps here, and the function itself none.
(module
  (func (export "__jz_base") (param i32) (result i32) (local $n i32)
    (local.set $n (i32.const 700000))
    (loop $on (br_if $on (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (i32.const 0))
  (func (export "visit") (result f64) (f64.const 1)))
