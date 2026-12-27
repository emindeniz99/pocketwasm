(module
  (func (export "loop") (param $n i32) (result i32) (local $s i32)
    (loop $l (local.set $s (i32.xor (i32.add (local.get $s) (i32.mul (local.get $n) (i32.const 31))) (i32.shr_u (local.get $s) (i32.const 3)))) (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1))))) (local.get $s))
  (func $fib (export "fib") (param $n i32) (result i32) (if (result i32) (i32.lt_s (local.get $n) (i32.const 2)) (then (local.get $n)) (else (i32.add (call $fib (i32.sub (local.get $n) (i32.const 1))) (call $fib (i32.sub (local.get $n) (i32.const 2))))))))
