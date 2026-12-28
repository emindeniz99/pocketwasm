;; A lock, an addition, a store and a load, three million times, at a place that stands in memory: ../lower/build.sh with the kind "entry" times it, as it is on a core with WASM_ATOMICS and after tools/lower on one of Tiny.
(module (memory (export "memory") 1 1 shared) (data (i32.const 0) "\08")
  (func (export "entry") (result i32) (local $i i32) (local $p i32)
    (local.set $p (i32.load (i32.const 0)))
    (loop $l
      (if (i32.atomic.rmw.cmpxchg (local.get $p) (i32.const 0) (i32.const 1)) (then unreachable))
      (drop (i32.atomic.rmw.add offset=8 (local.get $p) (local.get $i)))
      (i32.atomic.store (local.get $p) (i32.const 0))
      (drop (i32.atomic.load offset=8 (local.get $p)))
      (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 3000000))))
    (i32.atomic.load (i32.const 16))))
