;; Two interfaces have a record with the name item, and two an enum with the name kind.
(module (memory (export "memory") 1) (data (i32.const 16) "\07\00\00\00\20\00\00\00\03\00\00\00") (data (i32.const 32) "abc") (data (i32.const 48) "\20\00\00\00\03\00\00\00\07\00\00\00")
  (func (export "t:t/a#get") (result i32) (i32.const 16)) (func (export "t:t/b#find") (result i32) (i32.const 48)) (func (export "t:t/c#colour") (result i32) (i32.const 1)) (func (export "t:t/d#size") (result i32) (i32.const 1)))
