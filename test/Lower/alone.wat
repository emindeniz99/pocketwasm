;; What "-memory" is for: a module that shares its memory brings it, and the start of a thread gives -1. That import stands between two others, and another one has the same name.
(module
  (import "a" "f" (func $a (param i32)))
  (import "wasi" "thread-spawn" (func $s (param i32) (result i32)))
  (import "a" "g" (func $g (param i32)))
  (import "a" "m" (memory 1 4 shared))
  (import "wasi" "thread-spawn" (func $t (param i32)))
  (table (export "t") 2 funcref)
  (elem (i32.const 0) $g $s)
  (export "s" (func $s))
  (start $own)
  (func $own (call $a (i32.const 1)) (call $g (call $s (i32.const 2))) (call $t (memory.grow (i32.const 9)))))
