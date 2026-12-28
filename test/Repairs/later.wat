(module (import "guest:old/old" "shop-cost" (func (param i32) (result i32))) (memory (export "memory") 1) (func (export "guest:repairs/repairs#shop-cost") (param i32) (result i32) i32.const 3))
