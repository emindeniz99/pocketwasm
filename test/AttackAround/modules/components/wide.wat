;; A memory with addresses of 64 bits and more than 4 GB. The text stands behind 4 GB, and another one at the same place of the first 4 GB.
(component
  (import "say" (func $say (param "s" string)))
  (core module $Mem (memory (export "m") i64 65600))
  (core instance $mem (instantiate $Mem)) (alias core export $mem "m" (core memory $m))
  (core func $say (canon lower (func $say) (memory $m)))
  (core module $M (import "" "m" (memory i64 1)) (import "" "say" (func $say (param i64 i64)))
    (func (export "go") (i64.store (i64.const 64) (i64.const 0x676e6f7277)) (i64.store (i64.const 4294967360) (i64.const 0x7468676972)) (call $say (i64.const 4294967360) (i64.const 5))))
  (core instance $i (instantiate $M (with "" (instance (export "m" (memory $m)) (export "say" (func $say))))))
  (func (export "go") (canon lift (core func $i "go"))))
