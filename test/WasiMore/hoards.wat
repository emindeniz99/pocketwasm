;; Writes a value again and again, and keeps what it saw of each: see Program.cs.
(component
  (import "wasi:keyvalue/store@0.2.0-draft2" (instance $s
    (type $e0 (variant (case "no-such-store") (case "access-denied") (case "other" string)))
    (export "error" (type $e (eq $e0)))
    (export "bucket" (type $b (sub resource)))
    (export "open" (func (param "identifier" string) (result (result (own $b) (error $e)))))
    (export "[method]bucket.set" (func (param "self" (borrow $b)) (param "key" string) (param "value" (list u8)) (result (result (error $e)))))))
  (alias export $s "error" (type $error))
  (alias export $s "bucket" (type $bucket))
  (import "wasi:keyvalue/atomics@0.2.0-draft2" (instance $a
    (alias outer 1 $error (type $e0)) (export "error" (type $e (eq $e0)))
    (alias outer 1 $bucket (type $b0)) (export "bucket" (type $b (eq $b0)))
    (export "cas" (type $c (sub resource)))
    (export "[static]cas.new" (func (param "bucket" (borrow $b)) (param "key" string) (result (result (own $c) (error $e)))))))
  (core module $Memory (memory (export "m") 2) (func (export "r") (param i32 i32 i32 i32) (result i32) (i32.const 64)))
  (core instance $mem (instantiate $Memory))
  (alias core export $mem "m" (core memory $m))
  (alias core export $mem "r" (core func $r))
  (core func $open (canon lower (func $s "open") (memory $m) (realloc $r)))
  (core func $set (canon lower (func $s "[method]bucket.set") (memory $m) (realloc $r)))
  (core func $new (canon lower (func $a "[static]cas.new") (memory $m) (realloc $r)))
  (core module $M
    (import "" "m" (memory 2))
    (import "" "open" (func $open (param i32 i32 i32)))
    (import "" "set" (func $set (param i32 i32 i32 i32 i32 i32)))
    (import "" "new" (func $new (param i32 i32 i32 i32)))
    (func $bucket (result i32) (call $open (i32.const 0) (i32.const 0) (i32.const 16)) (i32.load (i32.const 20)))
    (func (export "values") (param i32) (local i32) (local.set 1 (call $bucket))
      (loop
        (call $set (local.get 1) (i32.const 1000) (i32.const 1) (i32.const 1000) (i32.const 60000) (i32.const 16))
        (call $new (local.get 1) (i32.const 1000) (i32.const 1) (i32.const 16))
        (br_if 0 (local.tee 0 (i32.sub (local.get 0) (i32.const 1))))))
    ;; The same with a name of 60,000 letters for which there is no value.
    (func (export "keys") (param i32) (local i32) (local.set 1 (call $bucket))
      (loop
        (call $new (local.get 1) (i32.const 1000) (i32.const 60000) (i32.const 16))
        (br_if 0 (local.tee 0 (i32.sub (local.get 0) (i32.const 1)))))))
  (core instance $i (instantiate $M (with "" (instance (export "m" (memory $m)) (export "open" (func $open)) (export "set" (func $set)) (export "new" (func $new))))))
  (func (export "values") (param "n" u32) (canon lift (core func $i "values")))
  (func (export "keys") (param "n" u32) (canon lift (core func $i "keys"))))
