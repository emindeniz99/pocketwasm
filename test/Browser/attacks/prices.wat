;; costs-N: what the counter has to take for it, and little more. The numbers stand in Counter.cs with the times that they come from.
(module
  (memory 1) (table 2000 funcref) (table $grows 4000 funcref) (elem $e func 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0)
  (func)
  (func (export "costs-4096-fill") (memory.fill (i32.const 0) (i32.const 0) (i32.const 65536)))
  (func (export "costs-2048-copy") (memory.copy (i32.const 0) (i32.const 0) (i32.const 32768)))
  (func (export "costs-8000-table-fill") (table.fill (i32.const 0) (ref.null func) (i32.const 1000)))
  (func (export "costs-8000-table-copy") (table.copy (i32.const 0) (i32.const 1000) (i32.const 1000)))
  (func (export "costs-1280-table-init") (table.init $e (i32.const 0) (i32.const 0) (i32.const 20)))
  (func (export "costs-1000-table-grow") (drop (table.grow $grows (ref.null func) (i32.const 0))))
  (func (export "costs-1000-memory-grow") (drop (memory.grow (i32.const 0))))
  (func (export "costs-80-table-set")
    (table.set (i32.const 0) (ref.null func)) (table.set (i32.const 0) (ref.null func)) (table.set (i32.const 0) (ref.null func)) (table.set (i32.const 0) (ref.null func)) (table.set (i32.const 0) (ref.null func))
    (table.set (i32.const 0) (ref.null func)) (table.set (i32.const 0) (ref.null func)) (table.set (i32.const 0) (ref.null func)) (table.set (i32.const 0) (ref.null func)) (table.set (i32.const 0) (ref.null func))))
