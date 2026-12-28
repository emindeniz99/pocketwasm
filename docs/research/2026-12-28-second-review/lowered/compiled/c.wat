(module
  (type $node (struct (field i32) (field (ref null $node))))
  ;; A list of n nodes that only the variable $l holds while it is made, then its sum. Between the nodes it makes some that nobody keeps.
  (func (export "run") (param $n i32) (result i32) (local $l (ref null $node)) (local $s i32) (local $k i32)
    (block $d (loop $next
      (br_if $d (i32.eqz (local.get $n)))
      (local.set $l (struct.new $node (local.get $n) (local.get $l)))
      (local.set $k (i32.const 40))
      (loop $waste (drop (struct.new $node (i32.const 1000000) (ref.null $node))) (br_if $waste (local.tee $k (i32.sub (local.get $k) (i32.const 1)))))
      (local.set $n (i32.sub (local.get $n) (i32.const 1)))
      (br $next)))
    (block $d (loop $next
      (br_if $d (ref.is_null (local.get $l)))
      (if (i32.gt_u (local.tee $k (i32.add (local.get $k) (i32.const 1))) (i32.const 100000)) (then (return (i32.const -1))))
      (local.set $s (i32.add (local.get $s) (struct.get $node 0 (local.get $l))))
      (local.set $l (struct.get $node 1 (local.get $l)))
      (br $next)))
    (local.get $s))
)
