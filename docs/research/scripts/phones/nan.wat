;; both have to give a NaN with the highest bit of the fraction set: 7FFC000000000000
(module
  (func (export "trunc") (result i64) (i64.reinterpret_f64 (f64.trunc (f64.reinterpret_i64 (i64.const 0x7ff4000000000000)))))
  (func (export "nearest") (result i64) (i64.reinterpret_f64 (f64.nearest (f64.reinterpret_i64 (i64.const 0x7ff4000000000000))))))
