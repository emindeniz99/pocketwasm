;; an array that a table of numbers of C# hides, out of its first value
(module
  (type $a (array (mut i8)))
  (table 10 externref (extern.convert_any (array.new $a (i32.const 1) (i32.const 1000))))
  (func (export "refused")))
