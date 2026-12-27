;; Tasks that say with task.return what they give: right, with another type, and with a text of another encoding.
(component
  (core module $Memory (memory (export "m") 1)) (core instance $mem (instantiate $Memory)) (alias core export $mem "m" (core memory $m))
  (core func $number (canon task.return (result u32))) (core func $letter (canon task.return (result char)))
  (core func $text (canon task.return (result string) (memory $m))) (core func $wide (canon task.return (result string) (memory $m) string-encoding=utf16))
  (core module $M (import "" "number" (func $number (param i32))) (import "" "letter" (func $letter (param i32))) (import "" "text" (func $text (param i32 i32))) (import "" "wide" (func $wide (param i32 i32))) (import "" "m" (memory 1)) (data (i32.const 8) "a\00b\00")
    (func (export "right") (call $number (i32.const 65))) (func (export "type") (call $letter (i32.const 65)))
    (func (export "text") (call $text (i32.const 8) (i32.const 1))) (func (export "encoding") (call $wide (i32.const 8) (i32.const 2))))
  (core instance $i (instantiate $M (with "" (instance (export "number" (func $number)) (export "letter" (func $letter)) (export "text" (func $text)) (export "wide" (func $wide)) (export "m" (memory $m))))))
  (func (export "right") async (result u32) (canon lift (core func $i "right") async)) (func (export "type") async (result u32) (canon lift (core func $i "type") async))
  (func (export "text") async (result string) (canon lift (core func $i "text") async (memory $m))) (func (export "encoding") async (result string) (canon lift (core func $i "encoding") async (memory $m))))
