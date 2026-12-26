;; The one thing of bridge.wat that a module of tools/lower still wants: C# finds a function that it got as a reference in this table. Its arrays stand in its own memory, where C# reads them. Bridge.cs has this module as bytes: build.sh.
(module
  (table (export "table") 1 funcref)
  (func (export "hold") (param funcref)
    (table.set 0 (i32.const 0) (local.get 0))))
