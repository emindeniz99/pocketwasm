(module (import "host" "$after$2" (func $after (param i64 i64) (result i64))) (import "host" "$cancel$1" (func $cancel (param i64) (result i64)))
  (func (export "run") (result i64) (drop (call $after (i64.const 0) (i64.const 0))) (call $cancel (i64.const 0x7FF8000500000000))))
