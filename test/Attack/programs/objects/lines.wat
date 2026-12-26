;; What a reading of Heap.cs and Snapshot.cs put into question: see Lines.cs.
(module
  (type $s (struct (field (mut i32)) (field (mut i32))))
  (type $l (struct (field i32) (field (ref null $l))))
  (type $a (array (mut i32)))
  (import "e" "x" (global $x externref))
  (global $g (mut (ref null $s)) (ref.null $s))
  (global $list (mut (ref null $l)) (ref.null $l))
  (global $keep (mut (ref null $a)) (ref.null $a))
  ;; An array full of 4242.
  (func (export "fill") (global.set $keep (array.new $a (i32.const 4242) (i32.const 100))))
  ;; What stands in the variable of a structure.
  (func (export "read") (result i32) (struct.get $s 1 (global.get $g)))
  (func (export "write") (param i32) (struct.set $s 0 (global.get $g) (local.get 0)))
  ;; A large array that nobody keeps.
  (func (export "array") (param i32) (drop (array.new_default $a (local.get 0))))
  ;; How many objects fit. The list goes away before.
  (func (export "push") (param i32)
    (loop $again
      (global.set $list (struct.new $l (local.get 0) (global.get $list)))
      (br_if $again (local.tee 0 (i32.sub (local.get 0) (i32.const 1))))))
  (func (export "clear") (global.set $list (ref.null $l)))
  ;; A number of C# as a structure.
  (func (export "number") (result i32) (struct.get $s 1 (ref.cast (ref $s) (any.convert_extern (global.get $x))))))
