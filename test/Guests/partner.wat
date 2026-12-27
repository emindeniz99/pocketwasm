;; Another plugin in the same store: one that waits for the game, and one that ends in a trap.
(module
  (import "partner" "ask" (func $ask))
  (func (export "wait") (call $ask))
  (func (export "trap") unreachable))
