(* standard FILE: smith.mjs with the interpreter of the standard in place of V8: runs the modules that smith/ wrote, and prints each line with what they did behind it, for Smith.cs. It has version 2.0. *)
open Wasm
open Types
open Values
open Common

let run m =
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

let () = judge "the standard" (function Decode.Code _ | Valid.Invalid _ -> true | _ -> false) run
