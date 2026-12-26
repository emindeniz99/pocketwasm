;; What C# cannot do with the objects of a module: read and write its arrays of 8 and 16 bits, and call a function that it holds as a reference. Bridge.cs has this module as bytes: build.sh.
;; Types are equal when they look the same, so these fit the arrays of each language that has plain ones: Dart, TeaVM, Scala.js, the texts of wasm:js-string.
(module
  (type $chars (array (mut i16)))
  (type $bytes (array (mut i8)))
  (type $list (array (mut externref)))
  (memory (export "memory") 1)
  (table (export "table") 1 funcref)
  ;; hold(function): C# finds it in the table.
  (func (export "hold") (param funcref)
    (table.set 0 (i32.const 0) (local.get 0)))
  ;; read16(array, from, count): count characters to the start of the memory, at most 32,768.
  (func (export "read16") (param $a (ref null $chars)) (param $from i32) (param $count i32) (local $i i32)
    (block $end
      (loop $next
        (br_if $end (i32.ge_u (local.get $i) (local.get $count)))
        (i32.store16 (i32.shl (local.get $i) (i32.const 1)) (array.get_u $chars (local.get $a) (i32.add (local.get $from) (local.get $i))))
        (local.set $i (i32.add (local.get $i) (i32.const 1)))
        (br $next))))
  ;; write16(array, to, count): the other way.
  (func (export "write16") (param $a (ref null $chars)) (param $to i32) (param $count i32) (local $i i32)
    (block $end
      (loop $next
        (br_if $end (i32.ge_u (local.get $i) (local.get $count)))
        (array.set $chars (local.get $a) (i32.add (local.get $to) (local.get $i)) (i32.load16_u (i32.shl (local.get $i) (i32.const 1))))
        (local.set $i (i32.add (local.get $i) (i32.const 1)))
        (br $next))))
  ;; read8(array, from, count): bytes, each as 16 bits.
  (func (export "read8") (param $a (ref null $bytes)) (param $from i32) (param $count i32) (local $i i32)
    (block $end
      (loop $next
        (br_if $end (i32.ge_u (local.get $i) (local.get $count)))
        (i32.store16 (i32.shl (local.get $i) (i32.const 1)) (array.get_u $bytes (local.get $a) (i32.add (local.get $from) (local.get $i))))
        (local.set $i (i32.add (local.get $i) (i32.const 1)))
        (br $next))))
  ;; A list of texts, and one place of it.
  (func (export "list") (param i32) (result (ref $list)) (array.new_default $list (local.get 0)))
  (func (export "set") (param (ref null $list)) (param i32) (param externref) (array.set $list (local.get 0) (local.get 1) (local.get 2))))
