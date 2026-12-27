;; the smallest that asks for all three: a call into the module, and one that goes back to the app
(module
  (import "app" "told" (func $told (param i32) (result i32)))
  (func (export "add") (param i32 i32) (result i32) local.get 0 local.get 1 i32.add)
  (func (export "back") (param i32) (result i32) local.get 0 call $told))
