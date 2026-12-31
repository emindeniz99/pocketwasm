(module
  (type $a (array (mut i64)))
  (memory (export "m") 1 200)
  (global $g (mut i64) (i64.const 0))
  (table 4 funcref) (elem (i32.const 0) $work)
  ;; allocates a GC array of n, loops n times touching memory, maybe grows it
  (func $work (export "work") (param $n i32) (result i32) (local $i i32) (local $arr (ref null $a))
    (local.set $arr (array.new_default $a (local.get $n)))
    (block $e (loop $l (br_if $e (i32.ge_u (local.get $i) (local.get $n)))
      (global.set $g (i64.add (global.get $g) (i64.const 1)))
      (i32.store8 (i32.and (local.get $i) (i32.const 0xffff)) (local.get $i))
      (local.set $i (i32.add (local.get $i) (i32.const 1))) (br $l)))
    (if (i32.and (local.get $n) (i32.const 1)) (then (drop (memory.grow (i32.const 1)))))
    (array.len (local.get $arr)))
  ;; a function that never ends, for paused-call churn
  (func (export "spin") (param i32) (result i32) (local $i i32) (loop $l (local.set $i (i32.add (local.get $i) (i32.const 1))) (br $l)) (i32.const 0)))
