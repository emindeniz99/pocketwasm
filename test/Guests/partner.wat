;; Another plugin in the same store: one that waits for the game, and one that ends in a trap.
(module
  (import "partner" "ask" (func $ask))
  (func (export "wait") (call $ask))
  (func (export "long") (local $i i32) (loop $l (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 100000)))))
  (func (export "trap") unreachable))
