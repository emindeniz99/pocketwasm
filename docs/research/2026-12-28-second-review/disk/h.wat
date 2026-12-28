(module
 (import "a" "g" (global i32))
 (import "a" "mem" (memory 1))
 (import "a" "tab" (table 2 funcref))
 (func (export "getg") (result i32) global.get 0))
