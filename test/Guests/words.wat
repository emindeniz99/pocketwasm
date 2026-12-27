;; For Compiled.cs: a guest whose guest_words does what the one of guest.kt never does.
(module
  (import "guest" "again" (func $again))
  (import "guest:kinds/kinds" "broken" (func $broken (result i32)))
  (tag $t (param i32))
  (memory (export "memory") 2)
  (global $how (mut i32) (i32.const 0))
  (data (i32.const 100) "\78\00\00\00\05\00\00\00" "\ff\ff\ff\ff\05\00\00\00" "\80\00\00\00\a0\86\01\00")
  (data (i32.const 128) "words")
  (func (export "throws") (param $how i32) (result i32)
    (i32.store (i32.const 100) (i32.const 128))
    (global.set $how (local.get $how))
    (if (i32.eq (local.get $how) (i32.const 9)) (then (return (i32.const 9))))
    (throw $t (local.get $how)))
  (func (export "again") (call $again))
  (func $deep (call $deep))
  (func (export "guest_words") (result i32)
    ;; 0: good. The number in the exception is the one that was thrown.
    (if (i32.ne (global.get $how) (block $h (result i32) (try_table (catch $t $h) (call $again)) (i32.const -1))) (then (unreachable)))
    (block $7 (block $6 (block $5 (block $4 (block $3 (block $2 (block $1 (block $0
      (br_table $0 $1 $2 $3 $4 $5 $6 $7 (global.get $how)))
      (return (i32.const 100)))
      ;; It lets the exception through.
      (call $again) (return (i32.const 100)))
      ;; A place outside of the memory, for the pair and for the text.
      (return (i32.const -4)))
      (return (i32.const 108)))
      ;; It does not end.
      (loop $l (br $l)))
      ;; The game's own method throws in it.
      (return (call $broken)))
      ;; A text of 100,000 letters.
      (return (i32.const 116)))
    ;; One exception after another.
    (call $deep) (throw $t (i32.const 7))))
