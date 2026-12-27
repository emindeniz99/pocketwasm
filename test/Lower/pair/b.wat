;; Catches what a.wat throws, and reads its objects.
(module (type $box (struct (field i32))) (tag $e (import "a" "e") (param i32)) (func $check (import "a" "check") (param i32) (result i32)) (func $make (import "a" "make") (param i32) (result (ref $box)))
 (func (export "try") (param i32) (result i32) (block $h (result i32) (try_table (result i32) (catch $e $h) (call $check (local.get 0))) (return)) (i32.const 100) (i32.add))
 (func (export "get") (param i32) (result i32) (struct.get $box 0 (call $make (local.get 0)))))
