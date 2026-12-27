;; For the browser's own engine, which takes no module with stacks.
(module
  (import "h" "text" (func $text (param i32 i32)))
  (import "h" "own" (func $own (param i32)))
  (memory (export "memory") 4)
  (func (export "endless texts") (loop (call $text (i32.const 0) (i32.const 60000)) (br 0)))
  (func (export "endless garbage of the game") (loop (call $own (i32.const 7)) (br 0))))
