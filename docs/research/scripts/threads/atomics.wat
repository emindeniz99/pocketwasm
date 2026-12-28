;; A lock, an addition, a store and a load, three million times: ../lower/build.sh with the kind "entry" times it, as it is on a core with WASM_ATOMICS and after tools/lower on one of Tiny.
(module (memory (export "memory") 1 1 shared)
  (func (export "entry") (result i32) (local $i i32)
    (loop $l
      (if (i32.atomic.rmw.cmpxchg (i32.const 8) (i32.const 0) (i32.const 1)) (then unreachable))
      (drop (i32.atomic.rmw.add (i32.const 16) (local.get $i)))
      (i32.atomic.store (i32.const 8) (i32.const 0))
      (drop (i32.atomic.load (i32.const 16)))
      (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 3000000))))
    (i32.atomic.load (i32.const 16))))
