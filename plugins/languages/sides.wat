;; What C# cannot do with a table and a memory of others: grow them. SideModules.cs has this module as bytes: build.sh.
(module
  (import "main" "table" (table $t 0 funcref))
  (import "main" "memory" (memory 0))
  (func (export "growTable") (param i32) (result i32) (table.grow $t (ref.null func) (local.get 0)))
  (func (export "growMemory") (param i32) (result i32) (memory.grow (local.get 0)))
  (func (export "zero") (param i32 i32) (memory.fill (local.get 0) (i32.const 0) (local.get 1))))
