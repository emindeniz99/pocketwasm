;; What a C program of Emscripten does for each pcall of Lua inside another one: a call through C# that catches.
(module
  (import "env" "invoke_ii" (func $invoke (param i32 i32) (result i32)))
  (import "env" "_emscripten_throw_longjmp" (func $jump))
  (memory (export "memory") 1) (global $threw (mut i32) (i32.const 0))
  (table (export "__indirect_function_table") 2 funcref) (elem (i32.const 1) $go)
  (func (export "emscripten_stack_get_current") (result i32) (i32.const 0)) (func (export "_emscripten_stack_restore") (param i32)) (func (export "setThrew") (param i32 i32) (global.set $threw (local.get 0)))
  ;; the last one jumps, and each jumps again
  (func $go (export "go") (param i32) (result i32) (local i32)
    (if (i32.eqz (local.get 0)) (then (call $jump)))
    (local.set 1 (call $invoke (i32.const 1) (i32.sub (local.get 0) (i32.const 1))))
    (if (global.get $threw) (then (global.set $threw (i32.const 0)) (call $jump)))
    (local.get 1)))
