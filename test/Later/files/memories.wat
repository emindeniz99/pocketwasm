;; A module with two memories, which copies from one to the other: run.sh translates it.
(module
  (memory (export "memory") 1) (memory $other 1 4)
  (data (memory $other) (i32.const 100) "\07\06\05\04")
  (func (export "copy") (param $more i32) (result i32)
    (drop (memory.grow $other (i32.const 1)))
    (i32.store $other (i32.const 70000) (local.get $more))
    (memory.copy 0 $other (i32.const 8) (i32.const 100) (i32.const 4))
    (i32.add (i32.add (i32.load8_u (i32.const 8)) (i32.load $other (i32.const 70000))) (memory.size $other))))
