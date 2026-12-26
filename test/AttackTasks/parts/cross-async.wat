;; The allocator looks for a place in a loop, as real ones do, and a slice can end there.
;; cross.wat with one function that makes a set to wait for, so the converter puts tasks into it.
(component
  (component $Inner
    (core module $Memory (memory (export "m") 8) (global $at (mut i32) (i32.const 1024))
      (func (export "r") (param i32 i32 i32 i32) (result i32) (global.set $at (i32.and (i32.add (global.get $at) (i32.const 7)) (i32.const -8))) (if (i32.gt_u (global.get $at) (i32.const 500000)) (then (global.set $at (i32.const 1024)))) (local.set 0 (global.get $at)) (local.set 1 (i32.const 5)) (loop $l (br_if $l (local.tee 1 (i32.sub (local.get 1) (i32.const 1))))) (global.set $at (i32.add (local.get 0) (local.get 3))) (local.get 0)))
    (core instance $mem (instantiate $Memory)) (alias core export $mem "m" (core memory $m)) (alias core export $mem "r" (core func $r))
    ;; gives the text back with each letter one further, and the number twice as large
    (core module $M (import "" "m" (memory 1)) (import "" "r" (func $r (param i32 i32 i32 i32) (result i32)))
      (func (export "f") (param $p i32) (param $n i32) (param $x i32) (result i32) (local $i i32) (local $o i32)
        (local.set $o (call $r (i32.const 0) (i32.const 0) (i32.const 8) (i32.const 16)))
        (block $e (loop $l (br_if $e (i32.ge_u (local.get $i) (local.get $n))) (i32.store8 (i32.add (local.get $p) (local.get $i)) (i32.add (i32.const 1) (i32.load8_u (i32.add (local.get $p) (local.get $i))))) (local.set $i (i32.add (local.get $i) (i32.const 1))) (br $l)))
        (i32.store (local.get $o) (local.get $p)) (i32.store offset=4 (local.get $o) (local.get $n)) (i32.store offset=8 (local.get $o) (i32.mul (local.get $x) (i32.const 2))) (local.get $o)))
    (core instance $i (instantiate $M (with "" (instance (export "m" (memory $m)) (export "r" (func $r))))))
    (func (export "f") (param "a" string) (param "x" u32) (result (tuple string u32)) (canon lift (core func $i "f") (memory $m) (realloc $r))))
  (instance $inner (instantiate $Inner))
  (core module $Memory (memory (export "m") 8) (global $at (mut i32) (i32.const 1024))
    (func (export "r") (param i32 i32 i32 i32) (result i32) (global.set $at (i32.and (i32.add (global.get $at) (i32.const 7)) (i32.const -8))) (if (i32.gt_u (global.get $at) (i32.const 500000)) (then (global.set $at (i32.const 1024)))) (local.set 0 (global.get $at)) (local.set 1 (i32.const 5)) (loop $l (br_if $l (local.tee 1 (i32.sub (local.get 1) (i32.const 1))))) (global.set $at (i32.add (local.get 0) (local.get 3))) (local.get 0)))
  (core instance $mem (instantiate $Memory)) (alias core export $mem "m" (core memory $m)) (alias core export $mem "r" (core func $r))
  (core func $f (canon lower (func $inner "f") (memory $m) (realloc $r)))
  (core module $M (import "" "f" (func $f (param i32 i32 i32 i32))) (import "" "m" (memory 1)) (import "" "r" (func $r (param i32 i32 i32 i32) (result i32)))
    ;; calls the other one three times
    (func (export "g") (param $p i32) (param $n i32) (param $x i32) (result i32) (local $o i32) (local $k i32)
      (local.set $o (call $r (i32.const 0) (i32.const 0) (i32.const 8) (i32.const 16))) (local.set $k (i32.const 3))
      (loop $l (call $f (local.get $p) (local.get $n) (local.get $x) (local.get $o)) (local.set $p (i32.load (local.get $o))) (local.set $n (i32.load offset=4 (local.get $o))) (local.set $x (i32.load offset=8 (local.get $o))) (br_if $l (local.tee $k (i32.sub (local.get $k) (i32.const 1))))) (local.get $o))
    (func (export "none")))
  (core instance $i (instantiate $M (with "" (instance (export "f" (func $f)) (export "m" (memory $m)) (export "r" (func $r))))))
  (core func $set (canon waitable-set.new))
  (core module $Sets (import "" "set" (func $set (result i32))) (func (export "set") (drop (call $set)))) (core instance $sets (instantiate $Sets (with "" (instance (export "set" (func $set))))))
  (func (export "none") async (canon lift (core func $sets "set")))
  (func (export "g") (param "a" string) (param "x" u32) (result (tuple string u32)) (canon lift (core func $i "g") (memory $m) (realloc $r))))
