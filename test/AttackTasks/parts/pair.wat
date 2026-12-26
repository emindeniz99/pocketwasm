;; One of several that call each other through C#. It has a box of its own, and doubles what comes out of a stream.
(component
  (type $s (stream u8))
  (import "t:t/peer" (instance $p (export "down" (func (param "n" u32) (result u32))) (export "slow-down" (func async (param "n" u32) (result u32)))))
  (core module $Memory (memory (export "m") 1)) (core instance $mem (instantiate $Memory)) (alias core export $mem "m" (core memory $m))
  (type $box' (resource (rep i32)))
  (core func $new (canon resource.new $box')) (core func $down (canon lower (func $p "down"))) (core func $slow (canon lower (func $p "slow-down")))
  (core func $ret (canon task.return (result $s))) (core func $retn (canon task.return (result u32))) (core func $snew (canon stream.new $s)) (core func $read (canon stream.read $s (memory $m))) (core func $write (canon stream.write $s (memory $m))) (core func $dr (canon stream.drop-readable $s)) (core func $dw (canon stream.drop-writable $s))
  (core module $M
    (import "" "m" (memory 1)) (import "" "new" (func $new (param i32) (result i32))) (import "" "down" (func $down (param i32) (result i32))) (import "" "slow" (func $slow (param i32) (result i32))) (import "" "ret" (func $ret (param i32))) (import "" "retn" (func $retn (param i32)))
    (import "" "snew" (func $snew (result i64))) (import "" "read" (func $read (param i32 i32 i32) (result i32))) (import "" "write" (func $write (param i32 i32 i32) (result i32))) (import "" "dr" (func $dr (param i32))) (import "" "dw" (func $dw (param i32)))
    (func (export "down") (param i32) (result i32) (if (result i32) (local.get 0) (then (i32.add (i32.const 1) (call $down (i32.sub (local.get 0) (i32.const 1))))) (else (i32.const 0))))
    (func (export "slow-down") (param i32) (call $retn (if (result i32) (local.get 0) (then (i32.add (i32.const 1) (call $slow (i32.sub (local.get 0) (i32.const 1))))) (else (i32.const 0)))))
    (func (export "make") (param i32) (result i32) (call $new (local.get 0)))
    (func (export "number") (param i32) (result i32) (local.get 0))
    ;; ends when nobody writes any more, or nobody reads
    (func (export "double") (param $in i32) (local $s i64) (local $out i32) (local $n i32) (local $i i32) (local $r i32)
      (local.set $s (call $snew)) (local.set $out (i32.wrap_i64 (i64.shr_u (local.get $s) (i64.const 32)))) (call $ret (i32.wrap_i64 (local.get $s)))
      (block $end (loop $l
        (local.set $r (call $read (local.get $in) (i32.const 1024) (i32.const 64)))
        (local.set $n (i32.shr_u (local.get $r) (i32.const 4)))
        (local.set $i (i32.const 0))
        (if (local.get $n) (then
          (loop $k (i32.store8 offset=1024 (local.get $i) (i32.mul (i32.load8_u offset=1024 (local.get $i)) (i32.const 2))) (br_if $k (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $n))))
          (local.set $i (i32.const 0))
          (loop $k (local.set $s (i64.extend_i32_u (call $write (local.get $out) (i32.add (i32.const 1024) (local.get $i)) (i32.sub (local.get $n) (local.get $i))))) (local.set $i (i32.add (local.get $i) (i32.wrap_i64 (i64.shr_u (local.get $s) (i64.const 4)))))
            (br_if $end (i32.and (i32.wrap_i64 (local.get $s)) (i32.const 15))) (br_if $k (i32.lt_u (local.get $i) (local.get $n))))))
        (br_if $l (i32.eqz (i32.and (local.get $r) (i32.const 15))))))
      (call $dr (local.get $in)) (call $dw (local.get $out))))
  (core instance $i (instantiate $M (with "" (instance (export "m" (memory $m)) (export "new" (func $new)) (export "down" (func $down)) (export "slow" (func $slow)) (export "ret" (func $ret)) (export "retn" (func $retn)) (export "snew" (func $snew)) (export "read" (func $read)) (export "write" (func $write)) (export "dr" (func $dr)) (export "dw" (func $dw))))))
  (func (export "down") (param "n" u32) (result u32) (canon lift (core func $i "down"))) (func (export "slow-down") async (param "n" u32) (result u32) (canon lift (core func $i "slow-down") async))
  (func (export "double") async (param "in" $s) (result $s) (canon lift (core func $i "double") async))
  (export $box "box" (type $box'))
  (func (export "[constructor]box") (param "n" u32) (result (own $box)) (canon lift (core func $i "make"))) (func (export "[method]box.number") (param "self" (borrow $box)) (result u32) (canon lift (core func $i "number"))))
