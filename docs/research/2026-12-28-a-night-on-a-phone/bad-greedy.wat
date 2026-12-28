;; Takes page after page and writes into each one, until there is no more. As the function of a frame it ends with an error then.
(module
  (memory (export "memory") 1)
  (func $all (export "all") (result i32) (local $at i32)
    (loop $more
      (local.set $at (memory.grow (i32.const 16)))
      (if (i32.ne (local.get $at) (i32.const -1)) (then
        (i32.store (i32.shl (local.get $at) (i32.const 16)) (i32.const 7))
        (br $more))))
    (memory.size))
  (func (export "frame") (param f32) (drop (call $all)) unreachable))
