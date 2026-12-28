;; Stack switching: a generator that hands out numbers, and the one who adds them.
(module
  (type $f (func)) (type $k (cont $f))
  (tag $gives (param i32))
  (global $to (mut i32) (i32.const 0))
  (func $numbers (local $i i32) (loop $l (suspend $gives (local.get $i)) (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (global.get $to)))))
  (elem declare func $numbers)
  (func (export "adds") (param $n i32) (result i32) (local $sum i32) (local $k (ref null $k))
    (global.set $to (local.get $n))
    (local.set $k (cont.new $k (ref.func $numbers)))
    (loop $l
      (block $on (result i32 (ref $k)) (resume $k (on $gives $on) (local.get $k)) (return (local.get $sum)))
      (local.set $k)
      (local.set $sum (i32.add (local.get $sum)))
      (br $l))
    (unreachable)))
