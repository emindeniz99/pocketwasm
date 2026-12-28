(module
 (import "h" "use" (func (param externref) (result i32)))
 (global (mut externref) (ref.null extern))
 (func (export "go") (result i32) global.get 0 call 0))
