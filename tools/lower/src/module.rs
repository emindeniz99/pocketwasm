//! Reads the module, decides how it will look, and writes the new one.
use crate::body::{Body, bytes, mem, zero};
use crate::fail;
use crate::plan::*;
use std::borrow::Cow;
use std::collections::{HashMap, HashSet};
use wasm_encoder::reencode::{Reencode, RoundtripReencoder};
use wasm_encoder::{CodeSection, ConstExpr, DataCountSection, DataSection, ElementSection, Elements, EntityType, ExportKind, ExportSection, Function, FunctionSection, GlobalSection, GlobalType, HeapType as NewHeap, ImportSection, Instruction as I, MemorySection, MemoryType, Module, RefType as Ref, StartSection, TableSection, TypeSection, ValType as V};
use wasmparser::{CompositeInnerType, ElementItems, ElementKind, ExternalKind, FuncToValidate, FunctionBody, HeapType, Operator as O, Parser, Payload, StorageType, TableInit, TypeRef, ValType, ValidPayload, Validator, ValidatorResources, WasmFeatures};

static RUNTIME: &[u8] = include_bytes!(concat!(env!("OUT_DIR"), "/runtime.wasm"));

/// What stands in the new module besides what the old one had.
pub struct Made<'a> {
    pub plan: Plan,
    /// The new number of each function, as calls inside have it.
    pub functions: Vec<u32>,
    pub limit: Option<u32>,
    globals: Vec<(V, bool, I<'static>)>,
    first_global: u32,
    first: u32, // the first function behind the old ones
    more: Vec<(u32, Option<Function>)>,
    names: HashMap<String, u32>,
    tag: Option<u32>,
    payload: Vec<Option<u32>>,
    arguments: HashMap<(V, usize), u32>,
    tail: Option<(u32, u32)>,
    bounces: Vec<(u32, Option<u32>)>,
    /// A second table for each that only calls read, with what a tail call may go to.
    pub twins: HashMap<u32, u32>,
    tables: Vec<Ref>, // which tables of our own: functions, functions that a tail call may reach, values of the game
    table_names: HashMap<&'static str, u32>,
    first_table: u32,
    types_at: u32,
    elements: Vec<(u32, wasmparser::Element<'a>)>,
}

impl<'a> Made<'a> {
    fn global(&mut self, t: V, mutable: bool, first: I<'static>) -> u32 { self.globals.push((t, mutable, first)); self.first_global + self.globals.len() as u32 - 1 }
    pub fn tag(&mut self) -> u32 { if let Some(t) = self.tag { return t } let g = self.global(V::I32, true, I::I32Const(0)); self.tag = Some(g); g }
    pub fn tag_number(&self, tag: u32) -> I<'a> { I::I32Const(tag as i32 + 1) }
    pub fn payload(&mut self, s: usize) -> u32 { if let Some(g) = self.payload[s] { return g } let t = self.plan.payload[s]; let g = self.global(t, true, zero(t)); self.payload[s] = Some(g); g }
    /// The global for an argument of a tail call: the arguments of one type share them.
    pub fn argument(&mut self, p: &[V], k: usize) -> u32 {
        let key = (p[k], p[..k].iter().filter(|&&t| t == p[k]).count());
        if let Some(&g) = self.arguments.get(&key) { return g }
        let g = self.global(p[k], true, zero(p[k]));
        self.arguments.insert(key, g);
        g
    }
    pub fn tail(&mut self) -> (u32, u32) { if let Some(t) = self.tail { return t } let t = (self.global(V::I32, true, I::I32Const(0)), self.global(V::I32, true, I::I32Const(0))); self.tail = Some(t); t }
    pub fn bounce(&mut self, t: u32, table: Option<u32>) -> usize { if let Some(i) = self.bounces.iter().position(|&x| x == (t, table)) { return i } self.bounces.push((t, table)); self.bounces.len() - 1 }
    fn own_table(&mut self, name: &'static str, t: Ref) -> u32 {
        if let Some(&i) = self.table_names.get(name) { return i }
        self.tables.push(t);
        let i = self.first_table + self.tables.len() as u32 - 1;
        self.table_names.insert(name, i);
        i
    }
    pub fn function_table(&mut self) -> u32 { self.own_table("functions", Ref::FUNCREF) }
    pub fn segment(&self, e: u32) -> u32 { self.plan.segments[&e] }
    pub fn function_types(&self) -> u32 { self.types_at }

    fn reserve(&mut self, t: u32) -> u32 { self.more.push((t, None)); self.first + self.more.len() as u32 - 1 }
    fn put(&mut self, f: u32, body: Function) { self.more[(f - self.first) as usize].1 = Some(body) }
    fn small(&mut self, p: &[V], r: &[V], locals: &[V], code: Vec<I>) -> u32 {
        let t = self.plan.add_type(p.to_vec(), r.to_vec());
        let f = self.reserve(t);
        self.put(f, plain(locals, code));
        f
    }

    pub fn runtime(&mut self, name: &str) -> u32 {
        if let Some(&f) = self.names.get(name) { return f }
        let f = match name {
            "function_out" => { let t = self.own_table("shown", Ref::FUNCREF); self.small(&[V::I32], &[V::Ref(Ref::FUNCREF)], &[], vec![I::LocalGet(0), I::I32Const(-1), I::I32Eq, I::If(wasm_encoder::BlockType::Result(V::Ref(Ref::FUNCREF))), I::RefNull(NewHeap::FUNC), I::Else, I::LocalGet(0), I::TableGet(t), I::End]) }
            "function_in" => { let t = self.function_table(); self.small(&[V::Ref(Ref::FUNCREF)], &[V::I32], &[], vec![I::LocalGet(0), I::RefIsNull, I::If(wasm_encoder::BlockType::Result(V::I32)), I::I32Const(-1), I::Else, I::LocalGet(0), I::I32Const(1), I::TableGrow(t), I::End]) }
            _ => fail(&format!("no function {name}")),
        };
        self.names.insert(name.to_string(), f);
        f
    }

    /// Adds the functions of runtime.wat. Its imported globals are numbers, and the rest that it imports is here.
    fn collector(&mut self, roots: u32, globals: u32, numbers: &[(&str, u32)]) {
        let (mut types, mut signatures, mut functions, mut constants, mut bodies, mut handles) = (vec![], vec![], vec![], vec![], vec![], 0);
        for p in Parser::new(0).parse_all(RUNTIME) {
            match p.unwrap() {
                Payload::TypeSection(r) => for t in r.into_iter_err_on_gc_types() {
                    let t = t.unwrap();
                    let own = |v: &[ValType]| v.iter().map(|&t| RoundtripReencoder.val_type(t).unwrap()).collect::<Vec<_>>();
                    types.push(self.plan.add_type(own(t.params()), own(t.results())));
                },
                Payload::ImportSection(r) => for i in r.into_imports() {
                    let i = i.unwrap();
                    match i.name { "roots" => functions.push(roots), "globals" => functions.push(globals), "handles" => handles = self.own_table("handles", Ref::EXTERNREF), "memory" => {}, n => constants.push(numbers.iter().find(|x| x.0 == n).unwrap().1) }
                },
                Payload::FunctionSection(r) => for t in r { let t = types[t.unwrap() as usize]; signatures.push(t); functions.push(self.reserve(t)) },
                Payload::ExportSection(r) => for e in r { let e = e.unwrap(); self.names.insert(e.name.to_string(), functions[e.index as usize]); },
                Payload::CodeSectionEntry(b) => bodies.push(b),
                _ => {}
            }
        }
        struct Moves { types: Vec<u32>, functions: Vec<u32>, handles: u32 }
        impl Reencode for Moves {
            type Error = std::convert::Infallible;
            fn type_index(&mut self, i: u32) -> Result<u32, wasm_encoder::reencode::Error<Self::Error>> { Ok(self.types[i as usize]) }
            fn function_index(&mut self, i: u32) -> Result<u32, wasm_encoder::reencode::Error<Self::Error>> { Ok(self.functions[i as usize]) }
            fn table_index(&mut self, _: u32) -> Result<u32, wasm_encoder::reencode::Error<Self::Error>> { Ok(self.handles) }
        }
        let mut moves = Moves { types, functions, handles };
        for (k, b) in bodies.into_iter().enumerate() {
            let mut f = moves.new_function_with_parsed_locals(&b).unwrap();
            for op in b.get_operators_reader().unwrap() {
                match op.unwrap() { O::GlobalGet { global_index } => { f.instruction(&I::I32Const(constants[global_index as usize] as i32)); } op => { f.instruction(&moves.instruction(op).unwrap()); } }
            }
            let to = moves.functions[2 + k];
            self.put(to, f);
        }
    }
}

fn plain(locals: &[V], code: Vec<I>) -> Function {
    let mut f = Function::new_with_locals_types(locals.iter().copied());
    for i in &code { f.instruction(i); }
    f.instruction(&I::End);
    f
}

pub fn lower<'w>(wasm: &'w [u8]) -> Vec<u8> {
    let mut features = WasmFeatures::default();
    features.insert(WasmFeatures::LEGACY_EXCEPTIONS);
    let mut validator = Validator::new_with_features(features);
    let mut bodies: Vec<(FuncToValidate<ValidatorResources>, FunctionBody)> = vec![];
    let (mut imports, mut defined, mut tables, mut memories, mut globals, mut exports, mut start, mut elements, mut data) = (vec![], vec![], vec![], vec![], vec![], vec![], None, vec![], vec![]);
    let mut tags: Vec<u32> = vec![];
    let mut end = None;
    for p in Parser::new(0).parse_all(wasm) {
        let p = p.unwrap_or_else(|e| fail(&e.to_string()));
        match validator.payload(&p).unwrap_or_else(|e| fail(&e.to_string())) { ValidPayload::Func(f, b) => bodies.push((f, b)), ValidPayload::End(t) => end = Some(t), _ => {} }
        match p {
            Payload::ImportSection(r) => for i in r.into_imports() { imports.push(i.unwrap()) },
            Payload::FunctionSection(r) => for t in r { defined.push(t.unwrap()) },
            Payload::TableSection(r) => for t in r { tables.push(t.unwrap()) },
            Payload::MemorySection(r) => for t in r { memories.push(t.unwrap()) },
            Payload::GlobalSection(r) => for t in r { globals.push(t.unwrap()) },
            Payload::TagSection(r) => for t in r { tags.push(t.unwrap().func_type_idx) },
            Payload::ExportSection(r) => for t in r { exports.push(t.unwrap()) },
            Payload::StartSection { func, .. } => start = Some(func),
            Payload::ElementSection(r) => for t in r { elements.push(t.unwrap()) },
            Payload::DataSection(r) => for t in r { data.push(t.unwrap()) },
            _ => {}
        }
    }
    let end = end.unwrap();
    let types = end.as_ref();
    let count = types.core_type_count_in_module();
    let mut plan = Plan::default();

    // What it uses.
    let mut wants_segments: HashSet<u32> = HashSet::new();
    let mut touched_tables: HashSet<u32> = HashSet::new();
    let mut funcs: Vec<u32> = vec![]; // that something refers to
    for i in 0..count {
        match &types[types.core_type_at_in_module(i)].composite_type.inner { CompositeInnerType::Func(_) => {} _ => plan.objects = true }
    }
    let mut look = |op: &O, plan: &mut Plan| {
        use wasmparser::AbstractHeapType as H;
        uses(op, &mut |h| match h { HeapType::Abstract { ty: H::Func | H::NoFunc | H::Extern | H::NoExtern | H::Exn | H::NoExn, .. } => {} HeapType::Concrete(_) | HeapType::Exact(_) => plan.functions = true, _ => plan.objects = true });
        match *op {
            O::RefTestNonNull { .. } | O::RefTestNullable { .. } | O::RefCastNonNull { .. } | O::RefCastNullable { .. } | O::BrOnCast { .. } | O::BrOnCastFail { .. } | O::RefI31 | O::AnyConvertExtern | O::ExternConvertAny | O::RefEq => plan.objects = true,
            O::CallRef { .. } | O::ReturnCallRef { .. } => plan.functions = true,
            O::RefFunc { function_index } => funcs.push(function_index),
            O::ArrayNewElem { array_elem_index: e, .. } | O::ArrayInitElem { array_elem_index: e, .. } | O::TableInit { elem_index: e, .. } => { wants_segments.insert(e); }
            _ => {}
        }
    };
    let mut called: HashSet<(u32, u32)> = HashSet::new();
    let mut circle: HashSet<u32> = HashSet::new();
    let mut raw: Vec<(Vec<u32>, Vec<u32>, bool, Vec<u32>, Vec<u32>, bool)> = vec![];
    for (_, b) in &bodies {
        let mut x = (vec![], vec![], false, vec![], vec![], false);
        for op in b.get_operators_reader().unwrap() {
            let op = op.unwrap();
            look(&op, &mut plan);
            match op {
                O::Call { function_index } => x.0.push(function_index),
                O::CallIndirect { type_index, table_index } => { x.1.push(type_index); called.insert((type_index, table_index)); }
                O::CallRef { type_index } => x.1.push(type_index),
                O::Throw { .. } | O::ThrowRef | O::Rethrow { .. } => x.2 = true,
                O::TryTable { .. } | O::Try { .. } => x.5 = true,
                O::ReturnCall { function_index } => x.3.push(function_index),
                O::ReturnCallIndirect { type_index, table_index } => { x.4.push(type_index); called.insert((type_index, table_index)); circle.insert(table_index); }
                O::ReturnCallRef { type_index } => x.4.push(type_index),
                O::TableGet { table } | O::TableSet { table } | O::TableGrow { table } | O::TableFill { table } => { touched_tables.insert(table); }
                _ => {}
            }
        }
        x.0.sort(); x.0.dedup(); x.1.sort(); x.1.dedup(); x.3.sort(); x.3.dedup(); x.4.sort(); x.4.dedup();
        raw.push(x);
    }
    for g in &globals { for op in g.init_expr.get_operators_reader() { look(&op.unwrap(), &mut plan) } }
    for t in &tables { if let TableInit::Expr(e) = &t.init { for op in e.get_operators_reader() { look(&op.unwrap(), &mut plan) } } }
    for e in &elements { match &e.items {
        ElementItems::Functions(r) => for f in r.clone() { look(&O::RefFunc { function_index: f.unwrap() }, &mut plan) },
        ElementItems::Expressions(_, r) => for e in r.clone() { for op in e.unwrap().get_operators_reader() { look(&op.unwrap(), &mut plan) } }
    } }
    for e in &exports { if e.kind == ExternalKind::Func { look(&O::RefFunc { function_index: e.index }, &mut plan) } }
    // A type that the smallest core cannot say: one of a function, or without null.
    let mut say = |t: &ValType| if let ValType::Ref(r) = t { match r.heap_type() { HeapType::Concrete(_) | HeapType::Exact(_) => plan.functions = true, _ => {} } };
    for i in 0..count { if let CompositeInnerType::Func(f) = &types[types.core_type_at_in_module(i)].composite_type.inner { f.params().iter().chain(f.results()).for_each(&mut say) } }
    for (_, b) in &bodies { for l in b.get_locals_reader().unwrap() { say(&l.unwrap().1) } }
    for g in &globals { say(&g.ty.content_type) }
    for t in &tables { say(&ValType::Ref(t.ty.element_type)) }
    for i in &imports { match i.ty { TypeRef::Global(g) => say(&g.content_type), TypeRef::Table(t) => say(&ValType::Ref(t.element_type)), _ => {} } }
    plan.functions |= plan.objects;

    // The types: first what each is, then its parts, which may name later ones.
    for i in 0..count {
        let id = types.core_type_at_in_module(i);
        let shape = match &types[id].composite_type.inner { CompositeInnerType::Func(_) => Shape::Function, CompositeInnerType::Struct(_) => Shape::Struct(vec![], 0), CompositeInnerType::Array(_) => Shape::Array(StorageType::I8, 0), _ => fail("stack switching is not known here") };
        if matches!(shape, Shape::Function) { plan.function_ids.insert(id); }
        plan.list.push(Type { shape, id, low: 0 });
    }
    if !tags.is_empty() || imports.iter().any(|i| matches!(i.ty, TypeRef::Tag(_))) {
        plan.tags = imports.iter().filter_map(|i| if let TypeRef::Tag(t) = i.ty { Some(t.func_type_idx) } else { None }).chain(tags).collect();
        if imports.iter().any(|i| matches!(i.ty, TypeRef::Tag(_))) { fail("an imported tag is not known here yet") }
        for t in plan.tags.clone() {
            let CompositeInnerType::Func(f) = &types[types.core_type_at_in_module(t)].composite_type.inner else { unreachable!() };
            let low = plan.low_all(f.params());
            let mut used = vec![false; plan.payload.len()];
            let mut slots = vec![];
            for t in low {
                let s = match (0..plan.payload.len()).find(|&s| !used[s] && plan.payload[s] == t) { Some(s) => s, None => { plan.payload.push(t); used.push(false); plan.payload.len() - 1 } };
                used[s] = true;
                slots.push(s);
            }
            plan.tag_slots.push(slots);
        }
    }
    for i in 0..count as usize {
        match &types[plan.list[i].id].composite_type.inner {
            CompositeInnerType::Func(f) => { let (p, r) = (plan.low_all(f.params()), plan.low_all(f.results())); plan.list[i].low = plan.add_type(p, r) }
            CompositeInnerType::Struct(s) => {
                let mut at = 4;
                let mut fields = vec![];
                for f in s.fields.iter() {
                    let slots = match f.element_type { StorageType::Val(t) => plan.low(t), _ => vec![V::I32] };
                    let size = match f.element_type { StorageType::I8 => 1, StorageType::I16 => 2, _ => 4 };
                    at = (at + size - 1) / size * size;
                    let next = at + match f.element_type { StorageType::I8 => 1, StorageType::I16 => 2, _ => slots.iter().map(|&t| bytes(t)).sum() };
                    fields.push(Field { at, storage: f.element_type, slots });
                    at = next;
                }
                plan.list[i].shape = Shape::Struct(fields, at);
            }
            CompositeInnerType::Array(a) => { let s = a.0.element_type; let shift = plan.shift(a.0.element_type); plan.list[i].shape = Shape::Array(s, shift) }
            _ => {}
        }
    }
    plan.number(&types, count);

    let mut import_functions = vec![];
    for i in &imports { if let TypeRef::Func(_) = i.ty { plan.signatures.push(import_type(&i.ty)); import_functions.push(i) } }
    plan.imported = plan.signatures.len() as u32;
    plan.signatures.extend(&defined);
    let low = |plan: &Plan, t: &u32| plan.list[*t as usize].low;
    plan.facts = vec![Facts::default(); plan.imported as usize];
    for (k, x) in raw.iter().enumerate() {
        let me = plan.imported + k as u32;
        let f = Facts { calls: x.0.clone(), indirect: x.1.iter().map(|t| low(&plan, t)).collect(), throws: x.2, tails: x.3.iter().copied().filter(|&f| f != me).collect(), indirect_tails: x.4.iter().map(|t| low(&plan, t)).collect(), selves: x.3.contains(&me), tries: x.5 };
        plan.facts.push(f);
    }
    funcs.sort(); funcs.dedup();
    for f in funcs { plan.slot(f); }
    plan.look();
    for f in 0..plan.facts.len() { if plan.escapes[f] { for t in plan.facts[f].tails.clone() { plan.slot(t); } } }

    let mut m = Made { first_global: 0, first: 0, functions: vec![], limit: None, globals: vec![], more: vec![], names: HashMap::new(), tag: None, payload: vec![None; plan.payload.len()], arguments: HashMap::new(), tail: None, bounces: vec![], twins: HashMap::new(), tables: vec![], table_names: HashMap::new(), first_table: 0, types_at: 0, elements: vec![], plan };
    let objects = m.plan.objects;
    m.first = plan_imports(&m) + defined.len() as u32;
    let roots = m.plan.imported;
    m.functions = (0..m.plan.signatures.len() as u32).map(|f| if f < m.plan.imported { f } else { f + objects as u32 }).collect();

    // Imports, and functions in front of those that take or give what the game sees otherwise than the module.
    let mut section: Vec<(&str, &str, EntityType)> = vec![];
    let signature = |m: &mut Made, t: u32| -> (Vec<V>, Vec<V>, u32) {
        let CompositeInnerType::Func(f) = &types[types.core_type_at_in_module(t)].composite_type.inner else { unreachable!() };
        let (p, r): (Vec<V>, Vec<V>) = (f.params().iter().map(|&t| m.plan.host(t)).collect(), f.results().iter().map(|&t| m.plan.host(t)).collect());
        let i = m.plan.add_type(p.clone(), r.clone());
        (p, r, i)
    };
    let mut import_globals = vec![];
    for i in &imports {
        match i.ty {
            TypeRef::Func(t) => { let (_, _, n) = signature(&mut m, t); section.push((i.module, i.name, EntityType::Function(n))); }
            TypeRef::Global(g) => {
                let host = m.plan.host(g.content_type);
                section.push((i.module, i.name, GlobalType { val_type: host, mutable: g.mutable, shared: false }.into()));
                import_globals.push((g, host));
            }
            TypeRef::Memory(t) => { section.push((i.module, i.name, RoundtripReencoder.memory_type(t).unwrap().into())); m.plan.memory = Some(t) }
            TypeRef::Table(t) => { section.push((i.module, i.name, table_type(&m.plan, t).into())); m.plan.tables.push(Table { ty: t, to: Some(m.plan.tables.len() as u32), array: None }) }
            _ => fail("this kind of import is not known here"),
        }
    }
    let table_imports = m.plan.tables.len() as u32;
    if objects { let t = m.plan.add_type(vec![V::I32; 5], vec![V::I32]); section.push(("lower", "roots", EntityType::Function(t))); }

    // The memory: the module's own part first, as it sees it. Its places stay as they are, also for the game. Behind it, far enough for what it may grow to, stand the objects.
    if m.plan.memory.is_none() { m.plan.memory = memories.first().copied() }
    if memories.len() > 1 { fail("several memories are not known here yet") }
    if m.plan.memory.is_some_and(|t| t.memory64) { fail("a memory of 64 bits is not known here yet") }
    m.first_global = import_globals.len() as u32;
    let mut first_page = 0;
    if objects {
        if let Some(t) = m.plan.memory {
            first_page = t.maximum.unwrap_or(512).min(512).max(t.initial) as u32;
            m.limit = Some(m.global(V::I32, true, I::I32Const((t.initial * 65536) as i32)));
        }
        m.plan.base = first_page * 65536;
    }

    // Tables: those that only calls read stay tables of functions.
    let own_first = tables.len();
    let mut new_tables = vec![];
    for (k, t) in tables.iter().enumerate() {
        let old = table_imports + k as u32;
        let kind = m.plan.kind(t.ty.element_type.heap_type());
        let mistaken = kind == Kind::Function && objects && called.iter().any(|&(x, t)| t == old && m.plan.mistaken(x, m.plan.list[x as usize].low));
        let exported = exports.iter().any(|e| e.kind == ExternalKind::Table && e.index == old);
        let plain = kind == Kind::Function && (exported || !touched_tables.contains(&old)) && !mistaken || kind == Kind::Extern && (exported || !objects) || !m.plan.functions;
        if kind == Kind::Exception { fail("a table of exceptions is not known here yet") }
        if plain { m.plan.tables.push(Table { ty: t.ty, to: Some(table_imports + new_tables.len() as u32), array: None }); new_tables.push(t) }
        else if !objects { m.plan.tables.push(Table { ty: t.ty, to: Some(table_imports + new_tables.len() as u32), array: None }); new_tables.push(t) }
        else { let g = m.global(V::I32, true, I::I32Const(-1)); m.plan.tables.push(Table { ty: t.ty, to: None, array: Some(g) }) }
    }
    let _ = own_first;
    m.first_table = table_imports + new_tables.len() as u32;
    if m.plan.escapes.contains(&true) { for t in circle { if let (Some(n), false) = (m.plan.tables[t as usize].to, touched_tables.contains(&t) || t < table_imports || exports.iter().any(|e| e.kind == ExternalKind::Table && e.index == t)) { m.tables.push(Ref::FUNCREF); m.twins.insert(n, m.first_table + m.tables.len() as u32 - 1); } } }

    // Globals: a first value that is one number stays, and the rest is counted at the start.
    let mut late = vec![];
    for (k, (g, host)) in import_globals.iter().enumerate() {
        let low = m.plan.low(g.content_type);
        let to = if low == [*host] { vec![k as u32] } else {
            if g.mutable { fail("an imported global that changes and has a reference is not known here yet") }
            let t = m.global(low[0], true, I::I32Const(-1));
            late.push(t);
            vec![t]
        };
        m.plan.globals.push(Global { ty: g.content_type, to, imported: true });
    }
    let mut init = vec![];
    for g in &globals {
        let low = m.plan.low(g.ty.content_type);
        let ops: Vec<O> = g.init_expr.get_operators_reader().into_iter().map(|o| o.unwrap()).collect();
        let simple = ops.len() == 2 && low.len() == 1 && match ops[0] { O::GlobalGet { global_index } => (global_index as usize) < import_globals.len() && m.plan.globals[global_index as usize].to[0] < m.first_global, O::RefFunc { .. } | O::RefNull { .. } => true, O::I32Const { .. } | O::I64Const { .. } | O::F32Const { .. } | O::F64Const { .. } => true, _ => false };
        let first = if simple {
            match ops[0] { O::RefFunc { function_index } => if low[0] == V::I32 { I::I32Const(m.plan.slots[&function_index] as i32) } else { I::RefFunc(m.functions[function_index as usize]) }, O::RefNull { .. } => if low[0] == V::I32 { I::I32Const(-1) } else { zero(low[0]) }, O::GlobalGet { global_index } => I::GlobalGet(global_index), O::I32Const { value } => I::I32Const(value), O::I64Const { value } => I::I64Const(value), O::F32Const { value } => I::F32Const(value.into()), O::F64Const { value } => I::F64Const(value.into()), _ => unreachable!() }
        } else if low[0] == V::I32 && matches!(g.ty.content_type, ValType::Ref(_)) && low.len() == 1 { I::I32Const(-1) } else { zero(low[0]) };
        let mut to = vec![];
        for (j, &t) in low.iter().enumerate() { let f = if j == 0 { first.clone() } else { zero(t) }; to.push(m.global(t, g.ty.mutable || !simple, f)) }
        if !simple { init.push((m.plan.globals.len(), g.init_expr.clone())) }
        m.plan.globals.push(Global { ty: g.ty.content_type, to, imported: false });
    }
    for e in &exports {
        if e.kind != ExternalKind::Global { continue }
        let g = &m.plan.globals[e.index as usize];
        if !matches!(g.ty, ValType::Ref(_)) { continue }
        let host = m.plan.host(g.ty);
        if m.plan.low(g.ty) != [host] { let to = m.global(host, true, zero(host)); m.plan.shown.insert(e.index, to); }
    }
    // Segments of elements that arrays want.
    if objects { for (k, e) in elements.iter().enumerate() {
        let array_table = matches!(e.kind, ElementKind::Active { table_index, .. } if m.plan.tables[table_index.unwrap_or(0) as usize].array.is_some());
        if array_table || wants_segments.contains(&(k as u32)) && !matches!(e.kind, ElementKind::Active { .. }) { let g = m.global(V::I32, true, I::I32Const(-1)); m.plan.segments.insert(k as u32, g); m.elements.push((k as u32, e.clone())) }
    } }

    // The numbers of the types, for the collector and for casts.
    let mut block: Vec<u32> = vec![];
    if objects {
        let total = m.plan.arrays.0 + m.plan.arrays.1;
        block = vec![0; 2 * total as usize];
        block[5] = 1;
        let types_at = m.plan.base + TYPES;
        for i in 0..m.plan.list.len() {
            let t = &m.plan.list[i];
            let Some(&(n, _)) = m.plan.ranges.get(&t.id) else { continue };
            match &t.shape {
                Shape::Struct(f, _) => {
                    let refs: Vec<u32> = f.iter().filter(|f| m.plan.is_reference(f.storage)).map(|f| f.at).collect();
                    if refs.is_empty() || block[2 * n as usize + 1] != 0 { continue }
                    block[2 * n as usize + 1] = types_at + 4 * block.len() as u32;
                    block.push(refs.len() as u32);
                    block.extend(refs);
                }
                Shape::Array(s, _) => block[2 * n as usize + 1] = m.plan.is_reference(*s) as u32,
                _ => {}
            }
        }
        m.types_at = types_at + 4 * block.len() as u32;
        for f in m.plan.slot_list.clone() { let t = &m.plan.list[m.plan.signatures[f as usize] as usize]; block.push(m.plan.ranges[&t.id].0) }
    }
    let heap = (m.plan.base + TYPES + 4 * block.len() as u32 + 0xffff) >> 16 << 16;
    let empty = m.plan.add_type(vec![], vec![]);
    let marks = if objects {
        let marks = m.reserve(empty);
        m.collector(roots, marks, &[("base", m.plan.base), ("types", m.plan.base + TYPES), ("stack", m.plan.base + BUFFERS), ("stack_end", m.plan.base + TYPES), ("heap", heap)]);
        Some(marks)
    } else { None };

    // Calls to the game.
    let convert = |m: &mut Made, code: &mut Vec<I<'w>>, low: V, host: V, t: ValType, out: bool| {
        if low == host { return }
        let kind = if let ValType::Ref(r) = t { m.plan.kind(r.heap_type()) } else { return };
        let f = m.runtime(match (kind, out) { (Kind::Function, true) => "function_out", (Kind::Function, false) => "function_in", (_, true) => "out", _ => "in" });
        code.push(I::Call(f));
    };
    let results = |m: &mut Made, code: &mut Vec<I<'w>>, r: &[V], h: &[V], old: &[ValType], out: bool, locals: &mut Vec<V>, first: u32| {
        if r == h { return }
        for &t in if out { r } else { h }.iter().rev() { code.push(I::LocalSet(first + locals.len() as u32)); locals.push(t) }
        for k in 0..r.len() { code.push(I::LocalGet(first + (r.len() - 1 - k) as u32)); convert(m, code, r[k], h[k], old[k], out) }
    };
    for f in 0..m.plan.imported {
        let t = m.plan.signatures[f as usize];
        let CompositeInnerType::Func(old) = &types[types.core_type_at_in_module(t)].composite_type.inner else { unreachable!() };
        let (hp, hr, _) = signature(&mut m, t);
        let l = m.plan.list[t as usize].low;
        let (p, r) = m.plan.types[l as usize].clone();
        if p == hp && r == hr { continue }
        let w = m.reserve(l);
        let mut code = vec![];
        for k in 0..p.len() { code.push(I::LocalGet(k as u32)); convert(&mut m, &mut code, p[k], hp[k], old.params()[k], true) }
        code.push(I::Call(f));
        let mut locals = vec![];
        results(&mut m, &mut code, &r, &hr, old.results(), false, &mut locals, p.len() as u32);
        m.put(w, plain(&locals, code));
        m.functions[f as usize] = w;
    }
    for (k, t) in late.iter().enumerate() {
        let _ = (k, t);
    }

    // The functions. One whose tail calls may go in a circle has an outer part that goes on until one ends.
    let direct = m.functions.clone();
    let mut inner = m.functions.clone();
    let mut code = CodeSection::new();
    let mut section_functions = FunctionSection::new();
    let mut made = vec![];
    let mut allocations = Default::default();
    for (k, (f, b)) in bodies.into_iter().enumerate() {
        let me = m.plan.imported + k as u32;
        let l = m.plan.list[defined[k] as usize].low;
        section_functions.function(l);
        let mut v = f.into_validator(allocations);
        let body = Body::new(&mut m, Some(end.as_ref()), me).run(&b, &mut v, l, defined[k]);
        allocations = v.into_allocations();
        if m.plan.escapes[me as usize] {
            let i = m.reserve(l);
            m.put(i, body);
            inner[me as usize] = i;
            made.push(None);
        } else { made.push(Some(body)) }
    }

    // What goes on with a tail call, for each list of results.
    let mut bouncers: HashMap<Vec<V>, u32> = HashMap::new();
    let tail_table = if m.tail.is_some() { Some(m.own_table("tails", Ref::FUNCREF)) } else { None };
    for (k, f) in made.iter_mut().enumerate() {
        if f.is_some() { continue }
        let me = m.plan.imported + k as u32;
        let (p, r) = m.plan.types[m.plan.list[defined[k] as usize].low as usize].clone();
        let (to, which) = m.tail();
        let b = match bouncers.get(&r) { Some(&b) => b, None => {
            let mut c = vec![I::Loop(wasm_encoder::BlockType::Empty)];
            for (n, (t, table)) in m.bounces.clone().into_iter().enumerate() {
                let table = table.map_or(tail_table.unwrap(), |t| m.twins[&t]);
                let (bp, br) = m.plan.types[t as usize].clone();
                if br != r { continue }
                c.extend([I::GlobalGet(which), I::I32Const(n as i32), I::I32Eq, I::If(wasm_encoder::BlockType::Empty)]);
                for k in 0..bp.len() { let g = m.argument(&bp, k); c.push(I::GlobalGet(g)) }
                c.extend([I::GlobalGet(to), I::I32Const(1), I::I32Sub, I::I32Const(0), I::GlobalSet(to), I::CallIndirect { type_index: t, table_index: table }, I::GlobalGet(to), I::I32Eqz, I::BrIf(2)]);
                c.extend(r.iter().map(|_| I::Drop));
                c.extend([I::Br(1), I::End]);
            }
            c.extend([I::Unreachable, I::End, I::Unreachable]);
            let b = m.small(&[], &r, &[], c);
            bouncers.insert(r.clone(), b);
            b
        } };
        let mut c: Vec<I> = (0..p.len() as u32).map(I::LocalGet).collect();
        c.extend([I::Call(inner[me as usize]), I::GlobalGet(to), I::I32Eqz, I::BrIf(0)]);
        c.extend(r.iter().map(|_| I::Drop));
        c.push(I::Call(b));
        *f = Some(plain(&[], c));
    }

    // Before the start function: what needs code.
    let mut first = vec![];
    for (k, (g, host)) in import_globals.iter().enumerate() {
        let low = m.plan.low(g.content_type);
        if low == [*host] { continue }
        first.push(I::GlobalGet(k as u32));
        convert(&mut m, &mut first, low[0], *host, g.content_type, false);
        first.push(I::GlobalSet(m.plan.globals[k].to[0]));
    }
    let late_tables: Vec<(u32, u64, Option<wasmparser::ConstExpr>, u32)> = tables.iter().enumerate().filter_map(|(k, t)| { let x = &m.plan.tables[table_imports as usize + k]; x.array.map(|g| (g, t.ty.initial, if let TableInit::Expr(e) = &t.init { Some(e.clone()) } else { None }, if m.plan.is_reference(StorageType::Val(ValType::Ref(t.ty.element_type))) { 2 } else { 3 })) }).collect();
    let listed = std::mem::take(&mut m.elements);
    let array = if objects { m.names["array"] } else { 0 };
    let fill = if objects { m.names["fill2"] } else { 0 };
    let range = if objects { m.names["range"] } else { 0 };
    let mut b = Body::new(&mut m, None, u32::MAX);
    b.out = first;
    let mut b = b;
    for (g, e) in &init { b.constant(e); b.set_globals(*g) }
    for (g, n, e, kind) in &late_tables {
        b.out.extend([I::I32Const(*kind as i32), I::I32Const(*n as i32), I::I32Const(2), I::Call(array), I::GlobalSet(*g), I::GlobalGet(*g), I::I32Const(9), I::I32Add]);
        match e { Some(e) => b.constant(e), None => b.out.push(I::I32Const(-1)) }
        b.out.extend([I::I32Const(*n as i32), I::Call(fill)]);
    }
    for (k, e) in &listed {
        let g = b.segment_global(*k);
        let (n, reference) = match &e.items { ElementItems::Functions(r) => (r.count(), false), ElementItems::Expressions(t, r) => (r.count(), b.is_reference(*t)) };
        b.out.extend([I::I32Const(if reference { 2 } else { 3 }), I::I32Const(n as i32), I::I32Const(2), I::Call(array), I::GlobalSet(g)]);
        b.out.extend([I::GlobalGet(g), I::I32Const(9), I::I32Add, I::I32Const(-1), I::I32Const(n as i32), I::Call(fill)]);
        match &e.items {
            ElementItems::Functions(r) => for (j, f) in r.clone().into_iter().enumerate() { let s = b.slot(f.unwrap()); b.out.extend([I::GlobalGet(g), I::I32Const(s as i32), I::I32Store(mem(9 + 4 * j as u32, 2))]) },
            ElementItems::Expressions(_, r) => for (j, e) in r.clone().into_iter().enumerate() { b.constant(&e.unwrap()); let l = b.held(); b.out.extend([I::GlobalGet(g), I::LocalGet(l), I::I32Store(mem(9 + 4 * j as u32, 2))]) },
        }
        if let ElementKind::Active { table_index, offset_expr } = &e.kind {
            let t = b.table_global(table_index.unwrap_or(0));
            b.out.push(I::GlobalGet(t));
            b.constant(offset_expr);
            b.out.extend([I::I32Const(n as i32), I::I32Const(2), I::Call(range), I::GlobalGet(g), I::I32Const(9), I::I32Add, I::I32Const(4 * n as i32), I::MemoryCopy { src_mem: 0, dst_mem: 0 }]);
            b.out.extend([I::I32Const(3), I::I32Const(0), I::I32Const(2), I::Call(array), I::GlobalSet(g)]);
        }
    }
    for g in b.shown() { b.show(g) }
    let (out, locals) = (std::mem::take(&mut b.out), std::mem::take(&mut b.new));
    drop(b);
    let begin = if out.is_empty() { start.map(|s| direct[s as usize]).filter(|_| !m.plan.throws[start.unwrap() as usize]) } else { None }.or_else(|| if out.is_empty() && start.is_none() { None } else {
        let mut c = out;
        if let Some(s) = start { c.push(I::Call(direct[s as usize])); if m.plan.throws[s as usize] { let t = m.tag(); c.extend([I::GlobalGet(t), I::If(wasm_encoder::BlockType::Empty), I::Unreachable, I::End]) } }
        Some(m.small(&[], &[], &locals, c))
    });

    if let Some(f) = marks {
        let mark = m.names["mark"];
        let mut c = vec![];
        let mut list: Vec<u32> = vec![];
        for g in &m.plan.globals { if matches!(g.ty, ValType::Ref(r) if matches!(m.plan.kind(r.heap_type()), Kind::Object | Kind::Extern)) { list.extend(&g.to) } }
        list.extend(m.plan.tables.iter().filter_map(|t| t.array));
        list.extend(m.plan.segments.values());
        list.sort();
        for g in list { c.extend([I::GlobalGet(g), I::Call(mark)]) }
        m.put(f, plain(&[], c));
    }

    // What the game calls: it has other types than the functions inside.
    let mut wrapped: HashMap<u32, u32> = HashMap::new();
    let mut wrap = |m: &mut Made<'w>, f: u32| -> u32 {
        if let Some(&w) = wrapped.get(&f) { return w }
                let t = m.plan.signatures[f as usize];
                let CompositeInnerType::Func(old) = &types[types.core_type_at_in_module(t)].composite_type.inner else { unreachable!() };
                let (hp, hr, h) = signature(m, t);
                let (p, r) = m.plan.types[m.plan.list[t as usize].low as usize].clone();
                let throws = m.plan.throws[f as usize];
                let w = if p == hp && r == hr && !throws { direct[f as usize] } else {
                    let w = m.reserve(h);
                    let mut c = vec![];
                    for k in 0..p.len() { c.push(I::LocalGet(k as u32)); convert(m, &mut c, p[k], hp[k], old.params()[k], false) }
                    c.push(I::Call(direct[f as usize]));
                    if throws { let t = m.tag(); c.extend([I::GlobalGet(t), I::If(wasm_encoder::BlockType::Empty), I::I32Const(0), I::GlobalSet(t), I::Unreachable, I::End]) }
                    let mut locals = vec![];
                    results(m, &mut c, &r, &hr, old.results(), true, &mut locals, p.len() as u32);
                    m.put(w, plain(&locals, c));
                    w
                };
        wrapped.insert(f, w);
        w
    };
    let mut export_section = ExportSection::new();
    for e in &exports {
        let index = match e.kind {
            ExternalKind::Func => wrap(&mut m, e.index),
            ExternalKind::Global => m.plan.shown.get(&e.index).copied().unwrap_or(m.plan.globals[e.index as usize].to[0]),
            ExternalKind::Table => m.plan.tables[e.index as usize].to.unwrap_or_else(|| fail("an exported table of objects is not known here")),
            ExternalKind::Memory => 0,
            _ => continue,
        };
        export_section.export(e.name, match e.kind { ExternalKind::Func => ExportKind::Func, ExternalKind::Global => ExportKind::Global, ExternalKind::Table => ExportKind::Table, _ => ExportKind::Memory }, index);
    }

    // The game can make an array for a function that takes one.
    if objects && exports.iter().any(|e| e.kind == ExternalKind::Func && matches!(&types[types.core_type_at_in_module(m.plan.signatures[e.index as usize])].composite_type.inner, CompositeInnerType::Func(f) if f.params().iter().any(|t| matches!(t, ValType::Ref(r) if m.plan.kind(r.heap_type()) == Kind::Object)))) { export_section.export("lower.array", ExportKind::Func, array); }

    let game = m.plan.slot_list.clone();
    let game: Option<Vec<u32>> = m.table_names.contains_key("shown").then(|| game.iter().map(|&f| wrap(&mut m, f)).collect());

    // Everything is known now.
    let mut out = Module::new();
    let mut s = ElementSection::new();
    for (k, e) in elements.iter().enumerate() {
        let gone = m.plan.segments.contains_key(&(k as u32));
        let to = |f: u32| direct[f as usize];
        let mut expressions = vec![];
        let list: Option<Vec<u32>> = match &e.items { ElementItems::Functions(r) => Some(r.clone().into_iter().map(|f| to(f.unwrap())).collect()), ElementItems::Expressions(t, r) => {
            let kind = m.plan.kind(t.heap_type());
            if !gone { for x in r.clone() { let ops: Vec<O> = x.unwrap().get_operators_reader().into_iter().map(|o| o.unwrap()).collect(); expressions.push(match ops[0] { O::RefFunc { function_index } => ConstExpr::ref_func(to(function_index)), O::RefNull { .. } => ConstExpr::ref_null(if kind == Kind::Function { NewHeap::FUNC } else { NewHeap::EXTERN }), O::GlobalGet { global_index } => ConstExpr::global_get(m.plan.globals[global_index as usize].to[0]), _ => fail("an element that needs code is not known here yet") }) } }
            None
        } };
        let extern_ = matches!(&e.items, ElementItems::Expressions(t, _) if m.plan.kind(t.heap_type()) == Kind::Extern);
        let items = if gone { Elements::Functions(Cow::Owned(vec![])) } else { match list { Some(l) => Elements::Functions(Cow::Owned(l)), None => Elements::Expressions(if extern_ { Ref::EXTERNREF } else { Ref::FUNCREF }, Cow::Owned(expressions)) } };
        match &e.kind {
            _ if gone => { s.passive(items); }
            ElementKind::Passive => { s.passive(items); }
            ElementKind::Declared => { s.declared(items); }
            ElementKind::Active { table_index, offset_expr } => {
                let t = m.plan.tables[table_index.unwrap_or(0) as usize].to.unwrap();
                s.active(if t == 0 && table_index.is_none() { None } else { Some(t) }, &constant(&m, offset_expr), items);
            }
        }
    }
    for (k, e) in elements.iter().enumerate() {
        let ElementKind::Active { table_index, offset_expr } = &e.kind else { continue };
        if m.plan.segments.contains_key(&(k as u32)) { continue }
        let Some(&t) = m.twins.get(&m.plan.tables[table_index.unwrap_or(0) as usize].to.unwrap()) else { continue };
        let list: Vec<u32> = match &e.items { ElementItems::Functions(r) => r.clone().into_iter().map(|f| inner[f.unwrap() as usize]).collect(), _ => fail("a tail call through a table of this kind is not known here yet") };
        s.active(Some(t), &constant(&m, offset_expr), Elements::Functions(list.into()));
    }
    if !m.plan.functions && !m.plan.slot_list.is_empty() { s.declared(Elements::Functions(m.plan.slot_list.iter().map(|&f| direct[f as usize]).collect())); }
    if let Some(&t) = m.table_names.get("functions") { s.active(Some(t), &ConstExpr::i32_const(0), Elements::Functions(m.plan.slot_list.iter().map(|&f| direct[f as usize]).collect())); }
    if let Some(l) = game { s.active(Some(m.table_names["shown"]), &ConstExpr::i32_const(0), Elements::Functions(l.into())); }
    if let Some(&t) = m.table_names.get("tails") { s.active(Some(t), &ConstExpr::i32_const(0), Elements::Functions(m.plan.slot_list.iter().map(|&f| inner[f as usize]).collect())); }
    let mut all = GlobalSection::new();
    for (t, mutable, first) in &m.globals { all.global(GlobalType { val_type: *t, mutable: *mutable, shared: false }, &expression(first)); }
    let mut t = TypeSection::new();
    for (p, r) in &m.plan.types { t.ty().function(p.iter().copied(), r.iter().copied()); }
    let whole = MemoryType { minimum: (heap >> 16) as u64, maximum: None, memory64: false, shared: false, page_size_log2: None };
    let mut s0 = ImportSection::new();
    for (module, name, t) in section { s0.import(module, name, if let (EntityType::Memory(_), true) = (&t, objects) { whole.into() } else { t }); }
    out.section(&t).section(&s0);
    for (_, f) in made.iter().enumerate() { code.function(f.as_ref().unwrap()); }
    for (t, f) in &m.more { section_functions.function(*t); code.function(f.as_ref().unwrap()); }
    out.section(&section_functions);
    let mut s2 = TableSection::new();
    for t in &new_tables { s2.table(table_type(&m.plan, t.ty)); if let TableInit::Expr(_) = t.init { fail("a table with a first value is not known here yet") } }
    for (k, t) in m.tables.iter().enumerate() { let handles = m.table_names.get("handles") == Some(&(m.first_table + k as u32)); s2.table(wasm_encoder::TableType { element_type: *t, table64: false, minimum: if handles { 1 } else if let Some((n, _)) = m.twins.iter().find(|x| *x.1 == m.first_table + k as u32) { new_tables[(n - table_imports) as usize].ty.initial } else { m.plan.slot_list.len() as u64 }, maximum: None, shared: false }); }
    if !new_tables.is_empty() || !m.tables.is_empty() { out.section(&s2); }
    let mut s3 = MemorySection::new();
    if imports.iter().any(|i| matches!(i.ty, TypeRef::Memory(_))) {}
    else if objects { s3.memory(whole); out.section(&s3); }
    else if let Some(t) = memories.first() { s3.memory(RoundtripReencoder.memory_type(*t).unwrap()); out.section(&s3); }
    out.section(&all).section(&export_section);
    if let Some(function_index) = begin { out.section(&StartSection { function_index }); }
    out.section(&s);
    let mut d = DataSection::new();
    for x in &data {
        match &x.kind { wasmparser::DataKind::Passive => { d.passive(x.data.iter().copied()); } wasmparser::DataKind::Active { offset_expr, .. } => { d.active(0, &constant(&m, offset_expr), x.data.iter().copied()); } }
    }
    if !block.is_empty() { d.active(0, &ConstExpr::i32_const((m.plan.base + TYPES) as i32), block.iter().flat_map(|x| x.to_le_bytes()).collect::<Vec<u8>>()); }
    out.section(&DataCountSection { count: d.len() }).section(&code).section(&d);
    let _ = first_page;
    out.finish()
}

fn plan_imports(m: &Made) -> u32 { m.plan.imported + m.plan.objects as u32 }

fn table_type(plan: &Plan, t: wasmparser::TableType) -> wasm_encoder::TableType {
    let V::Ref(element_type) = plan.host(ValType::Ref(t.element_type)) else { fail("a table of objects that the game has is not known here") };
    if t.table64 { fail("a table of 64 bits is not known here yet") }
    wasm_encoder::TableType { element_type: Ref { nullable: true, ..element_type }, table64: false, minimum: t.initial, maximum: t.maximum, shared: false }
}

fn expression(i: &I) -> ConstExpr {
    match *i { I::I32Const(x) => ConstExpr::i32_const(x), I::I64Const(x) => ConstExpr::i64_const(x), I::F32Const(x) => ConstExpr::f32_const(x), I::F64Const(x) => ConstExpr::f64_const(x), I::GlobalGet(x) => ConstExpr::global_get(x), I::RefNull(h) => ConstExpr::ref_null(h), I::RefFunc(f) => ConstExpr::ref_func(f), _ => unreachable!() }
}

fn constant(m: &Made, e: &wasmparser::ConstExpr) -> ConstExpr {
    let ops: Vec<O> = e.get_operators_reader().into_iter().map(|o| o.unwrap()).collect();
    match (ops.len(), &ops[0]) { (2, O::I32Const { value }) => ConstExpr::i32_const(*value), (2, O::GlobalGet { global_index }) if m.plan.globals[*global_index as usize].imported => ConstExpr::global_get(*global_index), _ => fail("a place that is counted is not known here yet") }
}
