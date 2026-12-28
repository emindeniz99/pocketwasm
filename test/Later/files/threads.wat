;; Built for threads: a counter under a lock, and a wait that ends when its time is over.
(module
  (import "env" "memory" (memory 1 16 shared))
  (import "wasi" "thread-spawn" (func $spawn (param i32) (result i32)))
  (func $lock (loop $again
    (if (i32.atomic.rmw.cmpxchg (i32.const 8) (i32.const 0) (i32.const 1))
      (then (drop (memory.atomic.wait32 (i32.const 8) (i32.const 1) (i64.const -1))) (br $again)))))
  (func $unlock (i32.atomic.store (i32.const 8) (i32.const 0)) (drop (memory.atomic.notify (i32.const 8) (i32.const 1))))
  (func (export "count") (param $n i32) (result i64)
    (loop $l
      (call $lock)
      (drop (i64.atomic.rmw.add (i32.const 16) (i64.extend_i32_u (local.get $n))))
      (call $unlock)
      (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (atomic.fence)
    (i64.atomic.load (i32.const 16)))
  ;; 2: its time was over.
  (func (export "rest") (param $ms i32) (result i32) (memory.atomic.wait32 (i32.const 24) (i32.const 0) (i64.mul (i64.extend_i32_u (local.get $ms)) (i64.const 1000000))))
  ;; -1: there is no other thread, so the plugin does the work itself.
  (func (export "start") (result i32) (call $spawn (i32.const 5))))
