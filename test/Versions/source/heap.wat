;; Lists of objects, most of them for nothing: what a module that tools/lower translated keeps in its memory, and C# collects.
(module
  (type $one (struct (field $n (mut i32)) (field $next (ref null $one))))
  (global $held (mut (ref null $one)) (ref.null $one))
  (func $list (param $n i32) (result (ref null $one)) (local $l (ref null $one))
    (loop $on (local.set $l (struct.new $one (local.get $n) (local.get $l))) (br_if $on (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (local.get $l))
  (func $sum (param $l (ref null $one)) (result i32) (local $s i32)
    (block $end (loop $on (br_if $end (ref.is_null (local.get $l)))
      (local.set $s (i32.add (local.get $s) (struct.get $one $n (local.get $l)))) (local.set $l (struct.get $one $next (local.get $l))) (br $on)))
    (local.get $s))
  ;; 3,000 lists of 1,000. One in a variable of a function and one in a global have to be whole at the end, as the last: 500500 each.
  (func (export "work") (result i32) (local $first (ref null $one)) (local $last (ref null $one)) (local $i i32)
    (local.set $first (call $list (i32.const 1000))) (global.set $held (call $list (i32.const 1000)))
    (loop $on (local.set $last (call $list (i32.const 1000))) (br_if $on (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 3000))))
    (i32.add (call $sum (global.get $held)) (i32.add (call $sum (local.get $first)) (call $sum (local.get $last))))))
