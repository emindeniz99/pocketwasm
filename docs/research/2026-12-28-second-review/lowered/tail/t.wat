(module
  (type $node (struct (field i32) (field (ref null $node))))
  ;; A circle of tail calls. The list is in no variable: only the argument of the next call has it.
  (func $a (param $n i32) (param $l (ref null $node)) (result i32) (local i32 i32 i32 i32 i32 i32 i32 i32)
    (if (i32.eqz (local.get $n)) (then (return (call $sum (local.get $l)))))
    (return_call $b (i32.sub (local.get $n) (i32.const 1)) (struct.new $node (local.get $n) (local.get $l))))
  (func $b (param $n i32) (param $l (ref null $node)) (result i32)
    (return_call $a (local.get $n) (local.get $l)))
  ;; -1 when the list has more than 5000 nodes: it has 3000 at most, so it is a circle.
  (func $sum (param $l (ref null $node)) (result i32) (local $s i32) (local $k i32)
    (block $d (loop $next
      (br_if $d (ref.is_null (local.get $l)))
      (if (i32.gt_u (local.tee $k (i32.add (local.get $k) (i32.const 1))) (i32.const 5000)) (then (return (i32.const -1))))
      (local.set $s (i32.add (local.get $s) (struct.get $node 0 (local.get $l))))
      (local.set $l (struct.get $node 1 (local.get $l)))
      (br $next)))
    (local.get $s))
  (func (export "run") (param i32) (result i32) (call $a (local.get 0) (ref.null $node)))
  ;; Another call of the game: it makes n objects that nobody keeps.
  (func (export "churn") (param $n i32) (result i32)
    (local $l (ref null $node)) (local i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64 i64)
    (block $d (loop $next
      (br_if $d (i32.eqz (local.get $n)))
      (local.set $l (struct.new $node (i32.const 1000000) (ref.null $node)))
      (local.set $n (i32.sub (local.get $n) (i32.const 1)))
      (br $next)))
    (struct.get $node 0 (local.get $l)))
)
