;; src/PocketWasm/Stacks.cs. No function can stand still in the middle in a browser.
(module (import "stacks-1" "suspend" (func)) (func (export "refused") (call 0)))
