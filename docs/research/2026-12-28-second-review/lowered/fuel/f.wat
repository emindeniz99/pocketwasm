(module
  (import "lower" "clean" (func $clean (param i32 i32 i32) (result i32)))
  (memory (export "memory") 1)
  (data (i32.const 128) "\00\00\00\80") ;; pages in use: -2^31
  ;; n collections, then a loop of `spin` million rounds
  (func (export "run") (param $n i32) (param $spin i32) (result i32) (local $i i32) (local $k i32)
    (block $d (loop $l (br_if $d (i32.eqz (local.get $n)))
      (drop (call $clean (i32.const 0) (i32.const 0) (i32.const 0)))
      (local.set $n (i32.sub (local.get $n) (i32.const 1))) (br $l)))
    (block $d (loop $l (br_if $d (i32.eq (local.get $k) (local.get $spin)))
      (local.set $i (i32.const 0))
      (loop $m (br_if $m (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 1000000))))
      (local.set $k (i32.add (local.get $k) (i32.const 1))) (br $l)))
    (local.get $k))
)
