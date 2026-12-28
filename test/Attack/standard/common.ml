(* What standard.ml and proven.ml have in common: the values that smith.mjs gives, and how it writes what it sees. *)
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

(* Each line of the file with what run says of its module. One that the referee does not know gets no line, and one that used up its stack neither, for each engine has another one. *)
let judge name unknown run =
  let f = open_in Sys.argv.(1) and others = ref 0 and deep = ref 0 in
  (try while true do
    let line = input_line f in
    match run (Decode.decode "module" (base64 (List.hd (String.split_on_char '\t' line)))) with
    | said -> print_string (line ^ "\t" ^ said ^ "\n")
    | exception (Eval.Exhaustion _ | Stack_overflow) -> incr deep
    | exception e when unknown e -> incr others
  done with End_of_file -> ());
  Printf.eprintf "%s: %d modules that it does not know, %d that use up its stack\n" name !others !deep
