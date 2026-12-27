(* What the code that Isabelle writes calls: the numbers and the memory of the interpreter that belongs to the standard. This part stands before it, after.ml behind its type of values. *)
open Wasm

let trap f = try Some (f ()) with Ixx.DivideByZero | Ixx.Overflow | Ixx.InvalidConversion -> None

module I32Wrapper = struct
  include I32
  let div_s a b = trap (fun () -> I32.div_s a b)
  let div_u a b = trap (fun () -> I32.div_u a b)
  let rem_s a b = trap (fun () -> I32.rem_s a b)
  let rem_u a b = trap (fun () -> I32.rem_u a b)
  let minus_one = -1l
  let int32_of_big_int n = Int64.to_int32 (Z.to_int64 (Z.signed_extract n 0 32))
  let big_int_of_int32 n = Z.of_int64 (Int64.logand (Int64.of_int32 n) 0xFFFFFFFFL)
end

module I64Wrapper = struct
  include I64
  let div_s a b = trap (fun () -> I64.div_s a b)
  let div_u a b = trap (fun () -> I64.div_u a b)
  let rem_s a b = trap (fun () -> I64.rem_s a b)
  let rem_u a b = trap (fun () -> I64.rem_u a b)
  let int64_of_big_int n = Z.to_int64 (Z.signed_extract n 0 64)
  let big_int_of_int64 n = Z.extract (Z.of_int64 n) 0 64
end

module F32Wrapper = F32
module F64Wrapper = F64

module I32Wrapper_convert = struct
  let wrap_i64 = I32_convert.wrap_i64
  let trunc_s_f32 x = trap (fun () -> I32_convert.trunc_f32_s x)
  let trunc_u_f32 x = trap (fun () -> I32_convert.trunc_f32_u x)
  let trunc_s_f64 x = trap (fun () -> I32_convert.trunc_f64_s x)
  let trunc_u_f64 x = trap (fun () -> I32_convert.trunc_f64_u x)
end

module I64Wrapper_convert = struct
  let extend_s_i32 = I64_convert.extend_i32_s
  let extend_u_i32 = I64_convert.extend_i32_u
  let trunc_s_f32 x = trap (fun () -> I64_convert.trunc_f32_s x)
  let trunc_u_f32 x = trap (fun () -> I64_convert.trunc_f32_u x)
  let trunc_s_f64 x = trap (fun () -> I64_convert.trunc_f64_s x)
  let trunc_u_f64 x = trap (fun () -> I64_convert.trunc_f64_u x)
end

module F32Wrapper_convert = struct
  let demote_f64 = F32_convert.demote_f64
  let convert_s_i32 = F32_convert.convert_i32_s
  let convert_u_i32 = F32_convert.convert_i32_u
  let convert_s_i64 = F32_convert.convert_i64_s
  let convert_u_i64 = F32_convert.convert_i64_u
end

module F64Wrapper_convert = struct
  let promote_f32 = F64_convert.promote_f32
  let convert_s_i32 = F64_convert.convert_i32_s
  let convert_u_i32 = F64_convert.convert_i32_u
  let convert_s_i64 = F64_convert.convert_i64_s
  let convert_u_i64 = F64_convert.convert_i64_u
end

module ImplWrapperTypes = struct
  type memory = Memory.t
  type host_function_t = int  (* its number in the list of after.ml *)
end

