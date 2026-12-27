(* standard FILE: smith.mjs with the interpreter of the standard in place of V8: runs the modules that smith/ wrote, and prints each line with what they did behind it, for Smith.cs. A module that it does not know (2.0 is what it has) gets no line, and one that used up its stack neither, for each engine has another one. *)
open Wasm
open Types
open Values

let numbers = [| 0; 1; -1; 7; 65535; 2147483647; -2147483648; 100 |]

let value t k =
  let n = numbers.(k land 7) in
  match t with
  | 'i' -> Num (I32 (Int32.of_int n))
  | 'l' -> Num (I64 (Int64.of_int n))
  | 'f' -> Num (F32 (F32.of_float (float n /. 2.)))
  | 'd' -> Num (F64 (F64.of_float (float n /. 2.)))
  | 'r' -> Ref (NullRef FuncRefType)
  | _ -> Ref (NullRef ExternRefType)

let reference = function
  | NullRef _ -> "null"
  | Instance.FuncRef _ -> "function"
  | _ -> "other"

let show = function
  | Num (I32 x) -> Int32.to_string x
  | Num (I64 x) -> Int64.to_string x
  | Num (F32 x) -> if F32.ne x x then "nan" else Int32.to_string (F32.to_bits x)
  | Num (F64 x) -> if F64.ne x x then "nan" else Int64.to_string (F64.to_bits x)
  | Vec _ -> "-"
  | Ref r -> reference r

(* JavaScript sees no difference between a whole number and a float. *)
let global v =
  let whole d =
    if d <> d then "nan"
    else if Float.is_integer d && d >= -2147483648. && d < 2147483648. then string_of_int (int_of_float d)
    else "f" in
  match v with
  | Num (F32 x) -> whole (F32.to_float x)
  | Num (F64 x) -> whole (F64.to_float x)
  | v -> show v

let has s part =
  let n = String.length part in
  let rec at i = i + n <= String.length s && (String.sub s i n = part || at (i + 1)) in
  at 0

exception Unknown of string

let why = function
  | Eval.Trap (_, m) ->
    if has m "unreachable" then "unreachable"
    else if has m "divide by zero" then "zero"
    else if has m "integer overflow" || has m "invalid conversion" then "overflow"
    else if has m "memory access" then "memory"
    else if has m "table access" || has m "undefined element" then "table"
    else if has m "uninitialized element" || has m "indirect call" then "call"
    else raise (Unknown m)
  | e -> raise e

let hash m =
  let h = ref 17l in
  let n = Int64.to_int (Memory.bound m) in
  let i = ref 0 in
  while !i < n do
    let s = Memory.load_bytes m (Int64.of_int !i) (min 65536 (n - !i)) in
    for k = 0 to String.length s / 4 - 1 do
      h := Int32.add (Int32.mul (Int32.logxor !h (String.get_int32_le s (k * 4))) 0x01000193l) (Int32.shift_right_logical !h 15)
    done;
    i := !i + 65536
  done;
  Printf.sprintf "m%d:%ld" (n / 65536) !h

let base64 s =
  let digit c = match c with 'A' .. 'Z' -> Char.code c - 65 | 'a' .. 'z' -> Char.code c - 71 | '0' .. '9' -> Char.code c + 4 | '+' -> 62 | _ -> 63 in
  let b = Buffer.create (String.length s) and have = ref 0 and n = ref 0 in
  String.iter (fun c -> if c <> '=' then begin
    have := (!have lsl 6 lor digit c) land 0xFFFFFF; n := !n + 6;
    if !n >= 8 then (n := !n - 8; Buffer.add_char b (Char.chr (!have lsr !n land 255)))
  end) s;
  Buffer.contents b

let letter = function
  | NumType I32Type -> 'i' | NumType I64Type -> 'l' | NumType F32Type -> 'f' | NumType F64Type -> 'd'
  | VecType _ -> 'v' | RefType FuncRefType -> 'r' | RefType ExternRefType -> 'e'

let run code =
  let m = Decode.decode "module" (base64 code) in
  Valid.check_module m;
  let calls = ref 0 and out = ref [] in
  let say s = out := s :: !out in
  let own = List.mapi (fun k i -> match Ast.import_type m i with
    | ExternFuncType (FuncType (_, results) as t) ->
      Instance.ExternFunc (Func.alloc_host t (fun _ -> incr calls; List.mapi (fun j t -> value (letter t) (!calls + j)) results))
    | ExternGlobalType (GlobalType (t, _) as g) -> Instance.ExternGlobal (Global.alloc g (value (letter t) k))
    | ExternTableType (TableType (_, t) as x) -> Instance.ExternTable (Table.alloc x (NullRef t))
    | ExternMemoryType x -> Instance.ExternMemory (Memory.alloc x)) m.Source.it.Ast.imports in
  let exports = match Eval.init m own with
    | one -> say "starts"; List.map snd one.Instance.exports
    | exception (Eval.Trap _ as e) -> say (why e); [] in
  let k = ref 0 in
  List.iter (function
    | Instance.ExternFunc f ->
      incr k;
      let FuncType (takes, results) = Func.type_of f in
      if List.exists (fun t -> letter t = 'v') (takes @ results) then say "-"
      else say (match Eval.invoke f (List.mapi (fun j t -> value (letter t) (!k + j)) takes) with
        | r -> String.concat " " (List.map show r)
        | exception (Eval.Trap _ as e) -> why e)
    | _ -> ()) exports;
  List.iter (function
    | Instance.ExternMemory m -> say (hash m)
    | Instance.ExternTable t -> say ("t" ^ Int32.to_string (Table.size t))
    | Instance.ExternGlobal g -> say ("g" ^ global (Global.load g))
    | Instance.ExternFunc _ -> ()) (own @ exports);
  say ("c" ^ string_of_int !calls);
  String.concat "|" (List.rev !out)

let () =
  let f = open_in Sys.argv.(1) and unknown = ref 0 and deep = ref 0 in
  (try while true do
    let line = input_line f in
    match run (List.hd (String.split_on_char '\t' line)) with
    | said -> print_string (line ^ "\t" ^ said ^ "\n")
    | exception (Decode.Code _ | Valid.Invalid _) -> incr unknown
    | exception (Eval.Exhaustion _ | Stack_overflow) -> incr deep
  done with End_of_file -> ());
  Printf.eprintf "the standard: %d modules that it does not know, %d that use up its stack\n" !unknown !deep
