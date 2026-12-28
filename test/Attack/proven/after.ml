
module ImplWrapper = struct
  open Arith
  open Wasm_Ast

  let bool b = if b then 1l else 0l
  let serialise_i32 x = Int64.of_int32 x
  let serialise_i64 (x : int64) = x
  let serialise_f32 x = Int64.of_int32 (F32.to_bits x)
  let serialise_f64 x = F64.to_bits x
  let deserialise (b : int64) = function
    | T_i32 -> ConstInt32 (Int64.to_int32 b)
    | T_i64 -> ConstInt64 b
    | T_f32 -> ConstFloat32 (F32.of_bits (Int64.to_int32 b))
    | T_f64 -> ConstFloat64 (F64.of_bits b)

  (* A byte after the other. No place is so large that it does not fit into 63 bits: k and off have 32 each. *)
  let load m (Nat k) (Nat off) (Nat n) =
    let at = Z.to_int64 (Z.add k off) and r = ref 0L in
    try
      for i = Z.to_int n - 1 downto 0 do
        r := Int64.logor (Int64.shift_left !r 8) (Int64.of_int (Memory.load_byte m (Int64.add at (Int64.of_int i))))
      done;
      Some !r
    with Memory.Bounds -> None

  let load_packed sx m k off (Nat n) _ =
    match load m k off (Nat n), sx with
    | Some b, S -> let s = 64 - 8 * Z.to_int n in Some (Int64.shift_right (Int64.shift_left b s) s)
    | r, _ -> r

  let store m (Nat k) (Nat off) b (Nat n) =
    let at = Z.add k off in
    if Z.gt (Z.add at n) (Z.of_int64 (Memory.bound m)) then None
    else begin
      for i = 0 to Z.to_int n - 1 do
        Memory.store_byte m (Int64.add (Z.to_int64 at) (Int64.of_int i)) (Int64.to_int (Int64.logand (Int64.shift_right_logical b (8 * i)) 255L))
      done;
      Some m
    end

  let store_packed = store
  let size m = Nat (Z.of_int32_unsigned (Memory.size m))
  let mem_grow_impl m (Nat n) =
    match Memory.grow m (Z.to_int32_unsigned n) with
    | () -> Some m
    | exception (Memory.SizeLimit | Memory.SizeOverflow | Memory.OutOfMemory) -> None

  (* The functions of C#, or here of the script. *)
  let hosts : (v list -> v list) list ref = ref []
  let host_apply_impl s _ f vs = Some (s, (Stdlib.List.nth !hosts f) vs)
end

