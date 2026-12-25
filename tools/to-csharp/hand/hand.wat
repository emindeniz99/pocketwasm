(module (memory (export "m") 16)
  (func $fib (export "fib") (param i32) (result i32)
    (if (result i32) (i32.lt_s (local.get 0) (i32.const 2)) (then (local.get 0))
      (else (i32.add (call $fib (i32.sub (local.get 0) (i32.const 1))) (call $fib (i32.sub (local.get 0) (i32.const 2)))))))
  ;; for n rounds: each word of 64 KB = itself * 5 + the round, and the sum of all
  (func (export "walk") (param $n i32) (result i32) (local $p i32) (local $s i32)
    (loop $rounds
      (local.set $p (i32.const 65532))
      (loop $words
        (i32.store (local.get $p) (i32.add (i32.mul (i32.load (local.get $p)) (i32.const 5)) (local.get $n)))
        (local.set $s (i32.add (local.get $s) (i32.load (local.get $p))))
        (br_if $words (local.tee $p (i32.sub (local.get $p) (i32.const 4)))))
      (br_if $rounds (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (local.get $s)))
