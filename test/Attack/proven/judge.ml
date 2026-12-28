(* judge FILE: as standard.ml, but functions run in the interpreter that Isabelle wrote out of its proof: Conrad Watt, "Mechanising and Verifying the WebAssembly Specification", in the Archive of Formal Proofs. Each of its steps is one of the standard: theorem run_step_sound.
   What is not proven: this file, which translates a module into its types; the numbers and the memory, which are those of the standard's own interpreter; how a module is set up, which that one does too.
   It has WebAssembly 1.0, and blocks and functions with several results. It does not say why something traps, so that is "trap" here. *)
open Wasm
open Types
open Common
module P = Proven
open P.Wasm_Ast

exception Unknown_part

let nat n = P.Arith.Nat (Z.of_int n)
let var x = P.Arith.Nat (Z.of_int32_unsigned x.Source.it)
let num = function I32Type -> T_i32 | I64Type -> T_i64 | F32Type -> T_f32 | F64Type -> T_f64
let typ = function NumType t -> num t | _ -> raise Unknown_part
let func (FuncType (a, b)) = Tf (List.map typ a, List.map typ b)

let value = function
  | Values.Num (Values.I32 x) -> ConstInt32 x
  | Values.Num (Values.I64 x) -> ConstInt64 x
  | Values.Num (Values.F32 x) -> ConstFloat32 x
  | Values.Num (Values.F64 x) -> ConstFloat64 x
  | _ -> raise Unknown_part

let back = function
  | ConstInt32 x -> Values.Num (Values.I32 x)
  | ConstInt64 x -> Values.Num (Values.I64 x)
  | ConstFloat32 x -> Values.Num (Values.F32 x)
  | ConstFloat64 x -> Values.Num (Values.F64 x)

let int_unop : Ast.IntOp.unop -> _ = function Clz -> Clz | Ctz -> Ctz | Popcnt -> Popcnt | ExtendS _ -> raise Unknown_part
let int_binop : Ast.IntOp.binop -> _ = function
  | Add -> Add | Sub -> Sub | Mul -> Mul | DivS -> Div S | DivU -> Div U | RemS -> Rem S | RemU -> Rem U
  | And -> And | Or -> Or | Xor -> Xor | Shl -> Shl | ShrS -> Shr S | ShrU -> Shr U | Rotl -> Rotl | Rotr -> Rotr
let int_relop : Ast.IntOp.relop -> _ = function
  | Eq -> Eq | Ne -> Ne | LtS -> Lt S | LtU -> Lt U | GtS -> Gt S | GtU -> Gt U | LeS -> Le S | LeU -> Le U | GeS -> Ge S | GeU -> Ge U
let float_unop : Ast.FloatOp.unop -> _ = function
  | Neg -> Neg | Abs -> Abs | Ceil -> Ceil | Floor -> Floor | Trunc -> Trunc | Nearest -> Nearest | Sqrt -> Sqrt
let float_binop : Ast.FloatOp.binop -> _ = function
  | Add -> Addf | Sub -> Subf | Mul -> Mulf | Div -> Divf | Min -> Min | Max -> Max | CopySign -> Copysign
let float_relop : Ast.FloatOp.relop -> _ = function Eq -> Eqf | Ne -> Nef | Lt -> Ltf | Gt -> Gtf | Le -> Lef | Ge -> Gef

let int_cvtop t : Ast.IntOp.cvtop -> _ = function
  | ExtendSI32 -> Cvtop (t, Convert, T_i32, Some S) | ExtendUI32 -> Cvtop (t, Convert, T_i32, Some U)
  | WrapI64 -> Cvtop (t, Convert, T_i64, None)
  | TruncSF32 -> Cvtop (t, Convert, T_f32, Some S) | TruncUF32 -> Cvtop (t, Convert, T_f32, Some U)
  | TruncSF64 -> Cvtop (t, Convert, T_f64, Some S) | TruncUF64 -> Cvtop (t, Convert, T_f64, Some U)
  | ReinterpretFloat -> Cvtop (t, Reinterpret, (if t = T_i32 then T_f32 else T_f64), None)
  | _ -> raise Unknown_part
let float_cvtop t : Ast.FloatOp.cvtop -> _ = function
  | ConvertSI32 -> Cvtop (t, Convert, T_i32, Some S) | ConvertUI32 -> Cvtop (t, Convert, T_i32, Some U)
  | ConvertSI64 -> Cvtop (t, Convert, T_i64, Some S) | ConvertUI64 -> Cvtop (t, Convert, T_i64, Some U)
  | PromoteF32 -> Cvtop (t, Convert, T_f32, None) | DemoteF64 -> Cvtop (t, Convert, T_f64, None)
  | ReinterpretInt -> Cvtop (t, Reinterpret, (if t = T_f32 then T_i32 else T_i64), None)

let pack = function Pack8 -> Tp_i8 | Pack16 -> Tp_i16 | Pack32 -> Tp_i32 | Pack64 -> raise Unknown_part

let block types = function
  | Ast.VarBlockType x -> func (List.nth types (Int32.to_int x.Source.it)).Source.it
  | Ast.ValBlockType None -> Tf ([], [])
  | Ast.ValBlockType (Some t) -> Tf ([], [typ t])

let rec instruction types i =
  let all = List.map (instruction types) in
  match i.Source.it with
  | Ast.Unreachable -> Unreachable | Ast.Nop -> Nop | Ast.Drop -> Drop | Ast.Select None -> Select
  | Ast.Select (Some [NumType _]) -> Select
  | Ast.Block (t, l) -> Block (block types t, all l)
  | Ast.Loop (t, l) -> Loop (block types t, all l)
  | Ast.If (t, a, b) -> If (block types t, all a, all b)
  | Ast.Br x -> Br (var x) | Ast.BrIf x -> Br_if (var x) | Ast.BrTable (l, x) -> Br_table (List.map var l, var x)
  | Ast.Return -> Return | Ast.Call x -> Call (var x)
  | Ast.CallIndirect (t, x) when t.Source.it = 0l -> Call_indirect (var x)
  | Ast.LocalGet x -> Get_local (var x) | Ast.LocalSet x -> Set_local (var x) | Ast.LocalTee x -> Tee_local (var x)
  | Ast.GlobalGet x -> Get_global (var x) | Ast.GlobalSet x -> Set_global (var x)
  | Ast.Load {ty; align; offset; pack = p} ->
    Load (num ty, (match p with None -> None | Some (n, SX) -> Some (pack n, S) | Some (n, ZX) -> Some (pack n, U)), nat align, P.Arith.Nat (Z.of_int32_unsigned offset))
  | Ast.Store {ty; align; offset; pack = p} ->
    Store (num ty, Option.map pack p, nat align, P.Arith.Nat (Z.of_int32_unsigned offset))
  | Ast.MemorySize -> Current_memory | Ast.MemoryGrow -> Grow_memory
  | Ast.Const c -> EConst (value (Values.Num c.Source.it))
  | Ast.Test (Values.I32 _) -> Testop (T_i32, Eqz) | Ast.Test (Values.I64 _) -> Testop (T_i64, Eqz)
  | Ast.Compare (Values.I32 o) -> Relop_i (T_i32, int_relop o) | Ast.Compare (Values.I64 o) -> Relop_i (T_i64, int_relop o)
  | Ast.Compare (Values.F32 o) -> Relop_f (T_f32, float_relop o) | Ast.Compare (Values.F64 o) -> Relop_f (T_f64, float_relop o)
  | Ast.Unary (Values.I32 o) -> Unop_i (T_i32, int_unop o) | Ast.Unary (Values.I64 o) -> Unop_i (T_i64, int_unop o)
  | Ast.Unary (Values.F32 o) -> Unop_f (T_f32, float_unop o) | Ast.Unary (Values.F64 o) -> Unop_f (T_f64, float_unop o)
  | Ast.Binary (Values.I32 o) -> Binop_i (T_i32, int_binop o) | Ast.Binary (Values.I64 o) -> Binop_i (T_i64, int_binop o)
  | Ast.Binary (Values.F32 o) -> Binop_f (T_f32, float_binop o) | Ast.Binary (Values.F64 o) -> Binop_f (T_f64, float_binop o)
  | Ast.Convert (Values.I32 o) -> int_cvtop T_i32 o | Ast.Convert (Values.I64 o) -> int_cvtop T_i64 o
  | Ast.Convert (Values.F32 o) -> float_cvtop T_f32 o | Ast.Convert (Values.F64 o) -> float_cvtop T_f64 o
  | _ -> raise Unknown_part

let place x l =
  let rec at i = function [] -> raise Not_found | y :: _ when y == x -> i | _ :: l -> at (i + 1) l in
  at 0 l

let run m =
  Valid.check_module m;
  let it = m.Source.it in
  let calls = ref 0 and out = ref [] in
  let say s = out := s :: !out in
  let types = it.Ast.types in
  let imports = List.map (Ast.import_type m) it.Ast.imports in
  let own = List.mapi (fun k i -> match i with
    | ExternFuncType t -> Instance.ExternFunc (Func.alloc_host t (fun _ -> raise Unknown_part))
    | ExternGlobalType (GlobalType (t, _) as g) -> Instance.ExternGlobal (Global.alloc g (Common.value (letter t) k))
    | ExternTableType (TableType (_, t) as x) -> Instance.ExternTable (Table.alloc x (Values.NullRef t))
    | ExternMemoryType x -> Instance.ExternMemory (Memory.alloc x)) imports in
  (* The standard's own interpreter sets it up. The start function runs here. *)
  let one, starts = match Eval.init {m with Source.it = {it with Ast.start = None}} own with
    | one -> Some one, true
    | exception Eval.Trap _ -> None, false in
  let state = match one with
    | None -> None
    | Some one ->
      P.ImplWrapper.hosts := [];
      let hosts = List.filter_map (function ExternFuncType t -> Some t | _ -> None) imports in
      let imported = List.mapi (fun k (FuncType (_, results) as t) ->
        P.ImplWrapper.hosts := !P.ImplWrapper.hosts @ [fun _ -> incr calls; List.mapi (fun j t -> value (Common.value (letter t) (!calls + j))) results];
        Func_host (func t, k)) hosts in
      let functions = imported @ List.map (fun f ->
        let f = f.Source.it in
        Func_native (nat 0, func (List.nth types (Int32.to_int f.Ast.ftype.Source.it)).Source.it, List.map typ f.Ast.locals, List.map (instruction types) f.Ast.body)) it.Ast.funcs in
      let table t = List.init (Int32.to_int (Table.size t)) (fun i -> match Table.load t (Int32.of_int i) with
        | Instance.FuncRef f -> Some (List.nth functions (place f one.Instance.funcs))
        | _ -> None) in
      let globals = List.map (fun g ->
        let GlobalType (_, m) = Global.type_of g in
        Global_ext ((if m = Mutable then T_mut else T_immut), value (Global.load g), ())) one.Instance.globals in
      let tables = List.map table one.Instance.tables in
      let first l = if l = [] then None else Some (nat 0) in
      let numbers l = List.mapi (fun i _ -> nat i) l in
      if List.length tables > 1 then raise Unknown_part;
      let instance = Inst_ext (List.map (fun t -> func t.Source.it) types, numbers functions, first tables, first one.Instance.memories, numbers globals, ()) in
      Some (ref (S_ext ([instance], functions, tables, one.Instance.memories, globals, ()))) in
  let call state f arguments =
    let S_ext (_, functions, _, _, _, _) = !state in
    let s, r = P.Wasm_Interpreter_Printing.run (nat 0) (!state, ([], List.map (fun v -> Basic (EConst v)) arguments @ [Callcl (List.nth functions f)])) in
    state := s;
    match r with
    | P.Wasm_Interpreter.RValue l -> String.concat " " (List.map (fun v -> show (back v)) l)
    | P.Wasm_Interpreter.RTrap -> "trap"
    | P.Wasm_Interpreter.RCrash P.Wasm_Interpreter.CExhaustion -> raise Stack_overflow
    | P.Wasm_Interpreter.RCrash P.Wasm_Interpreter.CError -> failwith "the proven interpreter says that the module is no right one" in
  let runs = match state with
    | None -> say "trap"; false
    | Some state ->
      let end_ = match it.Ast.start with None -> "" | Some x -> call state (Int32.to_int x.Source.it.Ast.sfunc.Source.it) [] in
      say (if end_ = "trap" then end_ else "starts"); end_ <> "trap" in
  let exports = if runs && starts then List.map (fun e -> e.Source.it.Ast.edesc.Source.it) it.Ast.exports else [] in
  let k = ref 0 in
  (match state with
  | Some state ->
    List.iter (function
      | Ast.FuncExport x ->
        incr k;
        let S_ext (_, functions, _, _, _, _) = !state in
        let f = Int32.to_int x.Source.it in
        let Tf (takes, _) = match List.nth functions f with Func_native (_, t, _, _) -> t | Func_host (t, _) -> t in
        let letter = function T_i32 -> 'i' | T_i64 -> 'l' | T_f32 -> 'f' | T_f64 -> 'd' in
        say (call state f (List.mapi (fun j t -> value (Common.value (letter t) (!k + j))) takes))
      | _ -> ()) exports
  | None -> ());
  let globals () = match state with Some s -> let S_ext (_, _, _, _, l, _) = !s in l | None -> [] in
  let shown i = match List.nth (globals ()) i with Global_ext (_, v, ()) -> "g" ^ global (back v) in
  let seen = ref 0 in
  List.iter (function
    | Instance.ExternMemory m -> say (hash m)
    | Instance.ExternTable t -> say ("t" ^ Int32.to_string (Table.size t))
    | Instance.ExternGlobal g -> say (if state = None then "g" ^ global (Global.load g) else shown !seen); incr seen
    | Instance.ExternFunc _ -> ()) own;
  (match one with
  | Some one ->
    List.iter (function
      | Ast.MemoryExport x -> say (hash (List.nth one.Instance.memories (Int32.to_int x.Source.it)))
      | Ast.TableExport x -> say ("t" ^ Int32.to_string (Table.size (List.nth one.Instance.tables (Int32.to_int x.Source.it))))
      | Ast.GlobalExport x -> say (shown (Int32.to_int x.Source.it))
      | Ast.FuncExport _ -> ()) exports
  | None -> ());
  say ("c" ^ string_of_int !calls);
  String.concat "|" (List.rev !out)

let () = judge "the proven interpreter" (function Decode.Code _ | Valid.Invalid _ | Unknown_part -> true | _ -> false) run
