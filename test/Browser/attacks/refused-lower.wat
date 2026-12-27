;; tools/lower makes these. The collector in it asks C# for the variables of all functions, and those of the browser are not there: it would free what is still used.
(module (import "lower" "roots" (func (param i32 i32 i32 i32 i32) (result i32))) (memory 1) (func (export "refused")))
