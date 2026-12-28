(module
  (type $node (struct (field i32) (field (ref null $node))))
  ;; A list of n nodes, and its length.
  (func (export "run") (param $n i32) (result i32) (local $l (ref null $node)) (local $k i32)
    (block $d (loop $next
      (br_if $d (i32.eqz (local.get $n)))
      (local.set $l (struct.new $node (local.get $n) (local.get $l)))
      (local.set $n (i32.sub (local.get $n) (i32.const 1)))
      (br $next)))
    (block $d (loop $next
      (br_if $d (ref.is_null (local.get $l)))
      (local.set $k (i32.add (local.get $k) (i32.const 1)))
      (local.set $l (struct.get $node 1 (local.get $l)))
      (br $next)))
    (local.get $k))
)
