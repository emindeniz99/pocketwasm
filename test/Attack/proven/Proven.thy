theory Proven
  imports
    "WebAssembly.Wasm_Interpreter_Printing"
    "WebAssembly.Wasm_Type_Abs_Printing"
    "HOL-Library.Code_Target_Nat"
begin

(* The archive writes these names with an underscore that stands for the argument. *)
code_printing
  constant serialise_i32 \<rightharpoonup> (OCaml) "ImplWrapper.serialise'_i32"
| constant serialise_i64 \<rightharpoonup> (OCaml) "ImplWrapper.serialise'_i64"
| constant serialise_f32 \<rightharpoonup> (OCaml) "ImplWrapper.serialise'_f32"
| constant serialise_f64 \<rightharpoonup> (OCaml) "ImplWrapper.serialise'_f64"

export_code open run in OCaml file_prefix proven

end
