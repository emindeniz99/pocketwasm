;; Each evil-*.wat gives JzScript something that JZ never makes. "run" is what C# calls.
(module (import "host" "take" (func (param i64) (result i64))) (func (export "run") (result i64) (i64.const 0)))
