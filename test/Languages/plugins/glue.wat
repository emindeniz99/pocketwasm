;; Beside plugin.ml: what OCaml calls "game_luck" and "game_damage", and the function that the game calls. A number of OCaml is an i31.
(module
  (import "env" "caml_callback_2" (func $call (param (ref eq) (ref eq) (ref eq)) (result (ref eq))))
  (import "game" "luck" (func $luck (param i32) (result i32)))
  ;; wasm_of_ocaml exports nothing but _start and the memory, so the function goes into a table of the game.
  (import "game" "functions" (table $functions 1 funcref))
  (elem (table $functions) (i32.const 0) func $damage)
  (global $damage_of_ocaml (mut (ref eq)) (ref.i31 (i32.const 0)))
  (func (export "game_luck") (param $most (ref eq)) (result (ref eq))
    (ref.i31 (call $luck (i31.get_s (ref.cast (ref i31) (local.get $most))))))
  ;; OCaml gives its function here when it starts.
  (func (export "game_damage") (param $f (ref eq)) (result (ref eq))
    (global.set $damage_of_ocaml (local.get $f))
    (ref.i31 (i32.const 0)))
  (func $damage (param $attack i32) (param $armor i32) (result i32)
    (i31.get_s (ref.cast (ref i31)
      (call $call (global.get $damage_of_ocaml) (ref.i31 (local.get $attack)) (ref.i31 (local.get $armor)))))))
