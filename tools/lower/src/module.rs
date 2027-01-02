//! Reads the module, decides how it will look, and writes the new one.
use crate::body::{Body, bytes, mem, zero};
use crate::fail;
use crate::plan::*;
use std::borrow::Cow;
use std::collections::{HashMap, HashSet};
use wasm_encoder::reencode::{Reencode, RoundtripReencoder};
use wasm_encoder::{CodeSection, ConstExpr, DataCountSection, DataSection, ElementSection, Elements, EntityType, ExportKind, ExportSection, Function, FunctionSection, GlobalSection, GlobalType, HeapType as NewHeap, ImportSection, Instruction as I, MemorySection, MemoryType, Module, RefType as Ref, StartSection, TableSection, TypeSection, ValType as V};
use wasmparser::{CompositeInnerType, ElementItems, ElementKind, ExternalKind, FuncToValidate, FunctionBody, HeapType, Operator as O, Parser, Payload, StorageType, TableInit, TypeRef, ValType, ValidPayload, Validator, ValidatorResources, WasmFeatures};

static VECTORS: &[u8] = include_bytes!(concat!(env!("OUT_DIR"), "/vectors.wasm"));
static RUNTIME: &[u8] = include_bytes!(concat!(env!("OUT_DIR"), "/runtime.wasm"));

/// What stands in the new module besides what the old one had.
pub struct Made<'a> {
    pub plan: Plan,
    /// The new number of each function, as calls inside have it.
    pub functions: Vec<u32>,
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
    wasm: &'a [u8],
    vectors: Option<Library>,
    /// How many segments of elements stand before the old ones.
    pub element_shift: u32,
    /// Functions as the game calls them, and those of them that stand in tables too.
    game: HashMap<(u32, bool), u32>,
    pub in_tables: HashMap<u32, u32>,
    inside: Option<u32>,
    /// For the words of an exception that nobody catches: the import guest.again, the function guest_words, and what the last such exception was.
    words: Option<(u32, u32, u32)>,
}

/// The functions of build.rs: the type of each, its body, and which stands for which operation.
struct Library { types: Vec<(Vec<V>, Vec<V>)>, functions: Vec<(u32, FunctionBody<'static>)>, names: HashMap<&'static str, u32>, made: HashMap<u32, u32> }

fn own(v: &[ValType]) -> Vec<V> { v.iter().map(|&t| RoundtripReencoder.val_type(t).unwrap()).collect() }

impl Library {
    fn read() -> Library {
        let mut l = Library { types: vec![], functions: vec![], names: HashMap::new(), made: HashMap::new() };
        let (mut signatures, mut k) = (vec![], 0);
        for p in Parser::new(0).parse_all(VECTORS) {
            match p.unwrap() {
                Payload::TypeSection(r) => for t in r.into_iter_err_on_gc_types() { let t = t.unwrap(); l.types.push((own(t.params()), own(t.results()))) },
                Payload::FunctionSection(r) => signatures = r.into_iter().map(|t| t.unwrap()).collect(),
                Payload::ExportSection(r) => for e in r { let e = e.unwrap(); l.names.insert(e.name, e.index); },
                Payload::CodeSectionEntry(b) => { l.functions.push((signatures[k], b)); k += 1 }
                _ => {}
            }
        }
        l
    }
}

impl<'a> Made<'a> {
    fn global(&mut self, t: V, mutable: bool, first: I<'static>) -> u32 { self.globals.push((t, mutable, first)); self.first_global + self.globals.len() as u32 - 1 }
    pub fn tag(&mut self) -> u32 { if let Some(t) = self.tag { return t } let g = self.global(V::I32, true, I::I32Const(0)); self.tag = Some(g); g }
    fn functions_before_code(&self) -> u32 { plan_imports(self) }
    fn inside(&mut self) -> u32 { if let Some(t) = self.inside { return t } let g = self.global(V::I32, true, I::I32Const(0)); self.inside = Some(g); g }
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

    /// The number of the operation when the instruction at this place is one of vectors.
    pub fn vector_at(&self, at: u64) -> Option<u32> {
        let b = &self.wasm[at as usize..];
        if b[0] != 0xFD { return None }
        // A number may have more bytes than it needs.
        let n = b[1..].iter().position(|x| *x < 128).unwrap();
        Some(b[1..n + 2].iter().rev().fold(0, |a, x| a << 7 | (x & 127) as u32))
    }

    /// Adds a function of build.rs, and those that it calls.
    fn vector_function(&mut self, f: u32) -> u32 {
        if let Some(&n) = self.vectors.as_ref().unwrap().made.get(&f) { return n }
        let l = self.vectors.as_ref().unwrap();
        let (t, body) = l.functions[f as usize].clone();
        let (p, r) = l.types[t as usize].clone();
        let mut out = RoundtripReencoder.new_function_with_parsed_locals(&body).unwrap();
        for op in body.get_operators_reader().unwrap() {
            let i = match op.unwrap() { O::Call { function_index } => I::Call(self.vector_function(function_index)), op => RoundtripReencoder.instruction(op).unwrap() };
            out.instruction(&i);
        }
        let t = self.plan.add_type(p, r);
        let n = self.reserve(t);
        self.put(n, out);
        self.vectors.as_mut().unwrap().made.insert(f, n);
        n
    }

    /// The function that lets a memory of the module grow: its pages, and those that it had, or -1.
    pub fn grow(&mut self, k: u32) -> u32 {
        let name = format!("grow {k}");
        if let Some(&f) = self.names.get(&name) { return f }
        let p = &self.plan.memories[k as usize];
        let (page, most, base, last, limit) = (p.page() as i64, p.most as i64, p.base, p.last, p.limit);
        let t = if p.ty.memory64 { V::I64 } else { V::I32 };
        // 1: the pages it had, 2: its bytes then.
        let mut c = vec![];
        let give = |c: &mut Vec<I<'a>>, x: &[I<'a>]| { c.extend_from_slice(x); if t == V::I32 { c.push(I::I32WrapI64) } };
        let stop = |c: &mut Vec<I<'a>>| { c.push(I::If(wasm_encoder::BlockType::Empty)); c.push(if t == V::I32 { I::I32Const(-1) } else { I::I64Const(-1) }); c.extend([I::Return, I::End]) };
        if limit.is_none() {
            // The engine's own memory, with numbers of 64 bits.
            c.extend([I::LocalGet(0), I::I64Const(65536), I::I64GtU]); stop(&mut c);
            c.extend([I::LocalGet(0), I::I32WrapI64, I::MemoryGrow(0), I::I64ExtendI32S]);
        } else {
            let limit = limit.unwrap();
            let bytes = [I::GlobalGet(limit), I::I64ExtendI32U];
            c.extend(bytes.clone()); c.extend([I::I64Const(page), I::I64ShrU, I::LocalSet(1), I::LocalGet(0)]);
            if t == V::I32 { c.push(I::I64ExtendI32U) }
            c.extend([I::LocalTee(2), I::I64Const((most as u64 >> page) as i64), I::LocalGet(1), I::I64Sub, I::I64GtU]); stop(&mut c);
            c.extend([I::LocalGet(2), I::I64Const(page), I::I64Shl]); c.extend(bytes); c.extend([I::I64Add, I::LocalSet(2)]);
            if last {
                // So much more of the engine's memory, when it needs more.
                c.extend([I::LocalGet(2), I::I64Const(base as i64 + 65535), I::I64Add, I::I64Const(16), I::I64ShrU, I::I32WrapI64, I::MemorySize(0), I::I32Sub, I::LocalTee(3), I::I32Const(0), I::I32GtS, I::If(wasm_encoder::BlockType::Empty), I::LocalGet(3), I::MemoryGrow(0), I::I32Const(-1), I::I32Eq]);
                stop(&mut c);
                c.push(I::End);
            }
            c.extend([I::LocalGet(2), I::I32WrapI64, I::GlobalSet(limit)]);
            give(&mut c, &[I::LocalGet(1)]);
        }
        let f = self.small(&[t], &[t], &[V::I64, V::I64, V::I32], c);
        self.names.insert(name, f);
        f
    }

    /// The trap for an exception that leaves the module. Its name says so among the calls of the trap, for without exceptions no engine can.
    fn uncaught(&mut self) -> u32 {
        if let Some(&f) = self.names.get("uncaught_exception") { return f }
        let mut c = vec![];
        // The module says the words, and the game makes a trap of them.
        if let Some((again, words, _)) = self.words { c.extend([I::Call(self.functions[words as usize]), I::Call(again)]) }
        c.push(I::Unreachable);
        let f = self.small(&[], &[], &[], c);
        self.names.insert("uncaught_exception".to_string(), f);
        f
    }

    pub fn runtime(&mut self, name: &str) -> u32 {
        if let Some(&f) = self.names.get(name) { return f }
        let f = match name {
            "function_out" => { let t = self.own_table("shown", Ref::FUNCREF); self.small(&[V::I32], &[V::Ref(Ref::FUNCREF)], &[], vec![I::LocalGet(0), I::I32Const(-1), I::I32Eq, I::If(wasm_encoder::BlockType::Result(V::Ref(Ref::FUNCREF))), I::RefNull(NewHeap::FUNC), I::Else, I::LocalGet(0), I::TableGet(t), I::End]) }
            // Both tables get it, so that it has the same number in them.
            "function_in" => { let t = self.function_table(); let shown = self.own_table("shown", Ref::FUNCREF); self.small(&[V::Ref(Ref::FUNCREF)], &[V::I32], &[], vec![I::LocalGet(0), I::RefIsNull, I::If(wasm_encoder::BlockType::Result(V::I32)), I::I32Const(-1), I::Else, I::LocalGet(0), I::I32Const(1), I::TableGrow(shown), I::Drop, I::LocalGet(0), I::I32Const(1), I::TableGrow(t), I::End]) }
            _ => {
                let f = self.vectors.get_or_insert_with(Library::read).names.get(name).copied().unwrap_or_else(|| fail(&format!("no function {name}")));
                self.vector_function(f)
            }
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
                    types.push(self.plan.add_type(own(t.params()), own(t.results())));
                },
                Payload::ImportSection(r) => for i in r.into_imports() {
                    let i = i.unwrap();
                    match i.name { "clean" => functions.push(roots), "variables" => functions.push(globals), "whole" => functions.push(roots + 1), "box" => functions.push(roots + 2), "unbox" => functions.push(roots + 3), "handles" => handles = self.own_table("handles", Ref::EXTERNREF), "memory" => {}, n => constants.push(numbers.iter().find(|x| x.0 == n).unwrap().1) }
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
                match op.unwrap() {
                    // Without a way out for objects nothing has to come back.
                    O::Call { function_index: 3 } if !self.plan.boxes => { f.instruction(&I::Unreachable); }
                    O::Call { function_index: 4 } if !self.plan.boxes => { f.instruction(&I::Drop).instruction(&I::I32Const(0)); }
                    O::GlobalGet { global_index } => { f.instruction(&I::I32Const(constants[global_index as usize] as i32)); } op => { f.instruction(&moves.instruction(op).unwrap()); } }
            }
            let to = moves.functions[5 + k];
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

/// The type of the only memory.
fn whole_memory(minimum: u64, maximum: Option<u64>) -> MemoryType { MemoryType { minimum, maximum, memory64: false, shared: false, page_size_log2: None } }

/// What a constant expression gives when it needs no global.
fn counted(e: &wasmparser::ConstExpr) -> Option<u64> {
    let mut s: Vec<(u64, bool)> = vec![];
    for op in e.get_operators_reader() {
        let op = op.unwrap();
        if let O::I32Const { value } = op { s.push((value as u32 as u64, false)); continue }
        if let O::I64Const { value } = op { s.push((value as u64, true)); continue }
        if let O::End = op { break }
        let (y, x) = (s.pop()?, s.pop()?);
        let r = match op { O::I32Add | O::I64Add => x.0.wrapping_add(y.0), O::I32Sub | O::I64Sub => x.0.wrapping_sub(y.0), O::I32Mul | O::I64Mul => x.0.wrapping_mul(y.0), _ => return None };
        s.push((if x.1 { r } else { r as u32 as u64 }, x.1));
    }
    s.pop().map(|x| x.0)
}

/// room: how many pages of 64 KB a memory may grow to that does not say it, when something stands behind it. 0: 64 in front of objects, 512 in front of another memory, and none when no function of the module makes it larger. hide: the game sees only the first of the memories that it could see. memory: the module brings the memory that it would import. has: what the app runs itself, out of PARTS.
pub struct Options { pub room: u64, pub hide: bool, pub memory: bool, pub has: WasmFeatures }

/// Which modules a valid one imports from, each once.
pub fn asks(wasm: &[u8]) -> Vec<&str> {
    let mut all = vec![];
    for p in Parser::new(0).parse_all(wasm) { if let Ok(Payload::ImportSection(r)) = p { for i in r.into_imports().flatten() { if !all.contains(&i.module) { all.push(i.module) } } } }
    all
}

/// What an app has to have so that this module starts there as it is, a line for each: words of Module.Parts, and "module name" or "module name il:d" for what the game itself gives, with the type as Imports.Add takes it when it has only plain ones.
/// A function of "http", "sockets" or "wasm" that is not there answers so, like one of "app", and a name with a blank in it is left out: the app then says it when it starts the module.
pub fn needs(wasm: &[u8]) -> String {
    let least = WasmFeatures::LIME1 | WasmFeatures::REFERENCE_TYPES | WasmFeatures::BULK_MEMORY;
    let all = PARTS.iter().fold(least, |sum, p| sum | p.1);
    let types = Validator::new_with_features(all).validate_all(wasm).unwrap_or_else(|e| fail(&e.to_string()));
    let types = types.as_ref();
    // GC_TYPES stands with the exceptions and belongs to the objects too.
    let mut said: Vec<String> = PARTS.iter().filter(|p| Validator::new_with_features(all.difference(p.1.difference(WasmFeatures::GC_TYPES))).validate_all(wasm).is_err()).map(|p| p.0.to_string()).collect();
    let mut functions = 0;
    for p in Parser::new(0).parse_all(wasm) { if let Ok(Payload::ImportSection(r)) = p { for i in r.into_imports().flatten() {
        let is_function = matches!(i.ty, TypeRef::Func(_) | TypeRef::FuncExact(_));
        functions += is_function as u32;
        let one = match i.module {
            "app" | "http" | "sockets" | "wasm" => "app".to_string(),
            "wasi_snapshot_preview1" | "wasi" => "wasi_snapshot_preview1".to_string(),
            m if m == "lower" || m.starts_with("stacks-") => m.to_string(),
            m if m.is_empty() || i.name.is_empty() || m.contains(' ') || i.name.contains(' ') || m.contains('\n') || i.name.contains('\n') => continue,
            m => {
                let letters = |all: &[ValType]| all.iter().map(|t| match *t { ValType::I32 => Some('i'), ValType::I64 => Some('l'), ValType::F32 => Some('f'), ValType::F64 => Some('d'), ValType::V128 => Some('v'), t if t == ValType::FUNCREF => Some('r'), t if t == ValType::EXTERNREF => Some('e'), _ => None }).collect::<Option<String>>();
                let of = is_function.then(|| types[types.core_function_at(functions - 1)].unwrap_func()).and_then(|f| Some(format!(" {}:{}", letters(f.params())?, letters(f.results())?)));
                format!("{m} {}{}", i.name, of.unwrap_or_default())
            }
        };
        if !said.contains(&one) { said.push(one) }
    } } }
    said.join("\n")
}

/// The new module, and for places in its file those in the old one: the second is where each new instruction comes from.
/// The words of Module.Parts of an app that say what it runs itself, and what that is. The order counts: lower.mjs names them by their place here.
pub const PARTS: [(&str, WasmFeatures); 11] = [
    ("simd", WasmFeatures::SIMD),
    ("relaxed-simd", WasmFeatures::RELAXED_SIMD),
    ("exceptions", WasmFeatures::EXCEPTIONS.union(WasmFeatures::GC_TYPES)),
    ("tail-calls", WasmFeatures::TAIL_CALL),
    ("function-references", WasmFeatures::FUNCTION_REFERENCES),
    ("gc", WasmFeatures::GC),
    ("memories", WasmFeatures::MULTI_MEMORY.union(WasmFeatures::MEMORY64).union(WasmFeatures::CUSTOM_PAGE_SIZES).union(WasmFeatures::MEMORY_CONTROL)),
    ("atomics", WasmFeatures::THREADS),
    ("stack-switching", WasmFeatures::STACK_SWITCHING),
    ("compact-imports", WasmFeatures::COMPACT_IMPORTS),
    ("wide-arithmetic", WasmFeatures::WIDE_ARITHMETIC),
];

pub struct Lowered { pub wasm: Vec<u8>, pub places: Vec<(u64, u64)> }

/// A module that needs nothing comes back as it is, and then there are no places.
pub fn lower(wasm: &[u8], options: &Options) -> Lowered {
    let least = WasmFeatures::LIME1 | WasmFeatures::REFERENCE_TYPES | WasmFeatures::BULK_MEMORY;
    let imports = || Parser::new(0).parse_all(wasm).any(|p| matches!(p, Ok(Payload::ImportSection(r)) if r.clone().into_imports().any(|i| matches!(i, Ok(i) if matches!(i.ty, TypeRef::Memory(_))))));
    // What the app has not is all translated, and with it what the app has: a module without them runs there too.
    if Validator::new_with_features(least | options.has).validate_all(wasm).is_ok() && !(options.memory && imports()) { return Lowered { wasm: wasm.to_vec(), places: vec![] } }
    if options.memory && imports() { if let Some((alone, from)) = no_threads(wasm) { return after(from, lower(&alone, options)) } }
    make(wasm, options, false).or_else(|| make(wasm, options, true)).unwrap()
}

/// A module that brings its memory shares it with nobody, so no thread can begin: the import wasi.thread-spawn becomes a function that gives -1, as the core does. None without that import.
fn no_threads(wasm: &[u8]) -> Option<(Vec<u8>, Vec<(u64, u64)>)> {
    struct Alone { spawn: u32, imported: u32, ty: u32 }
    impl Reencode for Alone {
        type Error = std::convert::Infallible;
        // It becomes the first function behind the imports.
        fn function_index(&mut self, f: u32) -> Result<u32, wasm_encoder::reencode::Error<Self::Error>> { Ok(if f == self.spawn { self.imported - 1 } else if f > self.spawn && f < self.imported { f - 1 } else { f }) }
        fn parse_import_section(&mut self, to: &mut ImportSection, from: wasmparser::ImportSectionReader<'_>) -> Result<(), wasm_encoder::reencode::Error<Self::Error>> {
            let mut functions = 0;
            for i in from.into_imports() {
                let i = i?;
                if matches!(i.ty, TypeRef::Func(_)) { functions += 1; if functions == self.spawn + 1 { continue } }
                to.import(i.module, i.name, self.entity_type(i.ty)?);
            }
            Ok(())
        }
        fn parse_function_section(&mut self, to: &mut FunctionSection, from: wasmparser::FunctionSectionReader<'_>) -> Result<(), wasm_encoder::reencode::Error<Self::Error>> {
            to.function(self.ty);
            wasm_encoder::reencode::utils::parse_function_section(self, to, from)
        }
        fn parse_code_section(&mut self, to: &mut CodeSection, from: wasmparser::CodeSectionReader<'_>) -> Result<(), wasm_encoder::reencode::Error<Self::Error>> {
            to.function(&plain(&[], vec![I::I32Const(-1)]));
            wasm_encoder::reencode::utils::parse_code_section(self, to, from)
        }
    }
    let types = Validator::new_with_features(features() | WasmFeatures::STACK_SWITCHING).validate_all(wasm).ok()?;
    let types = types.as_ref();
    let mut all = Alone { spawn: u32::MAX, imported: 0, ty: 0 };
    let bodies = |wasm: &[u8]| -> Vec<Vec<u64>> { Parser::new(0).parse_all(wasm).filter_map(|p| if let Ok(Payload::CodeSectionEntry(b)) = p { Some(b.get_operators_reader().unwrap().into_iter_with_offsets().map(|o| o.unwrap().1 as u64).collect()) } else { None }).collect() };
    for p in Parser::new(0).parse_all(wasm) {
        if let Ok(Payload::ImportSection(r)) = p { for i in r.into_imports() { let i = i.unwrap(); if let TypeRef::Func(t) = i.ty {
            let f = types[types.core_type_at_in_module(t)].unwrap_func();
            if (i.module, i.name) == ("wasi", "thread-spawn") && (f.params(), f.results()) == (&[ValType::I32], &[ValType::I32]) { all.spawn = all.imported; all.ty = t }
            all.imported += 1;
        } } }
    }
    let old = bodies(wasm);
    if all.spawn == u32::MAX || old.is_empty() { return None }
    let mut made = Module::new();
    all.parse_core_module(&mut made, Parser::new(0), wasm).unwrap_or_else(|e| fail(&e.to_string()));
    let made = made.finish();
    let mut places = vec![];
    for (k, new) in bodies(&made).into_iter().enumerate() { if k == 0 { places.push((new[0], 0)) } else { places.extend(new.into_iter().zip(old[k - 1].iter().copied())) } }
    Some((made, places))
}

/// The places of a module that was changed before it came here: from gives those between.
fn after(from: Vec<(u64, u64)>, mut made: Lowered) -> Lowered {
    // The app runs the rest itself.
    if made.places.is_empty() { made.places = from.iter().map(|x| (x.0, x.0)).collect() }
    // What stands before an instruction or is one of several that it became belongs to it. What has the place 0 comes from nowhere.
    made.places.retain_mut(|x| { let k = from.partition_point(|f| f.0 <= x.1); if k > 0 { x.1 = from[k - 1].1 } k > 0 && x.1 > 0 });
    made
}

fn features() -> WasmFeatures { WasmFeatures::default() | WasmFeatures::LEGACY_EXCEPTIONS | WasmFeatures::CUSTOM_PAGE_SIZES | WasmFeatures::WIDE_ARITHMETIC | WasmFeatures::COMPACT_IMPORTS | WasmFeatures::THREADS | WasmFeatures::MEMORY_CONTROL }

/// A module that is not valid, or one with stack switching: that becomes calls first.
fn switching(wasm: &[u8], options: &Options) -> Lowered {
    if let Err(e) = Validator::new_with_features(features() | WasmFeatures::STACK_SWITCHING).validate_all(wasm) { fail(&e.to_string()) }
    let (calls, from) = crate::switching::calls(wasm, false);
    after(from, lower(&calls, options))
}

/// None when it turns out that functions need their types while the module runs, for which there has to be a heap: objects.
fn make<'w>(wasm: &'w [u8], options: &Options, objects: bool) -> Option<Lowered> {
    let mut validator = Validator::new_with_features(features());
    let mut bodies: Vec<(FuncToValidate<ValidatorResources>, FunctionBody)> = vec![];
    let (mut imports, mut defined, mut tables, mut memories, mut globals, mut exports, mut start, mut elements, mut data) = (vec![], vec![], vec![], vec![], vec![], vec![], None, vec![], vec![]);
    let mut tags: Vec<u32> = vec![];
    let mut old_names: Vec<(u32, &str)> = vec![];
    let mut notes = vec![];
    let mut allocations = wasmparser::FuncValidatorAllocations::default();
    let mut end = None;
    for p in Parser::new(0).parse_all(wasm) {
        let p = p.unwrap_or_else(|e| fail(&e.to_string()));
        if let Payload::Version { encoding: wasmparser::Encoding::Component, .. } = p { fail("a component: plugins/components/publish.mjs makes one module of it, see docs/publish-component.md") }
        let Ok(valid) = validator.payload(&p) else { return Some(switching(wasm, options)) };
        match valid {
            // All of it is checked before anything is made of it, so that no other place has to think of damaged modules.
            ValidPayload::Func(f, b) => {
                let again = FuncToValidate { resources: f.resources.clone(), index: f.index, ty: f.ty, features: f.features };
                let mut v = again.into_validator(std::mem::take(&mut allocations));
                if v.validate(&b).is_err() { return Some(switching(wasm, options)) }
                allocations = v.into_allocations();
                bodies.push((f, b))
            }
            ValidPayload::End(t) => end = Some(t), _ => {} }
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
            // Names may be damaged, and then there are none.
            Payload::CustomSection(c) if NOTES.iter().any(|n| c.name().starts_with(n)) => notes.push(c),
            Payload::CustomSection(c) => if let wasmparser::KnownCustom::Name(r) = c.as_known() { for n in r { if let Ok(wasmparser::Name::Function(n)) = n { old_names.extend(n.into_iter().filter_map(|n| n.ok()).map(|n| (n.index, n.name))) } } }
            _ => {}
        }
    }
    if options.memory {
        // Imported ones have the first numbers, and keep them.
        let mut own: Vec<wasmparser::MemoryType> = imports.iter().filter_map(|i| if let TypeRef::Memory(t) = i.ty { Some(t) } else { None }).collect();
        imports.retain(|i| !matches!(i.ty, TypeRef::Memory(_)));
        own.append(&mut memories);
        memories = own;
    }
    let end = end.unwrap();
    let types = end.as_ref();
    let count = types.core_type_count_in_module();
    let mut plan = Plan::default();
    plan.objects = objects;

    // What it uses.
    let mut wants_segments: HashSet<u32> = HashSet::new();
    let mut touched_tables: HashSet<u32> = HashSet::new();
    let mut filled_tables: HashSet<u32> = HashSet::new();
    let mut copies: Vec<(u32, u32)> = vec![];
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
            _ => {}
        }
        if let O::ExternConvertAny = op { plan.boxes = true }
        match *op {
            O::ArrayNewElem { array_elem_index: e, .. } | O::ArrayInitElem { array_elem_index: e, .. } | O::TableInit { elem_index: e, .. } => { wants_segments.insert(e); }
            _ => {}
        }
    };
    let mut called: HashSet<(u32, u32)> = HashSet::new();
    // In order, as everything that the file is made of: the same file each time and on each device.
    let mut circle: std::collections::BTreeSet<u32> = Default::default();
    let mut raw: Vec<(Vec<u32>, Vec<u32>, bool, Vec<u32>, Vec<u32>, bool)> = vec![];
    let mut grows = false;
    // Whether calls of the module can wait, or wake those that others of its store left waiting.
    let seen = imports.iter().any(|i| matches!(i.ty, TypeRef::Memory(_))) || exports.iter().any(|e| e.kind == ExternalKind::Memory);
    let shared: Vec<bool> = imports.iter().filter_map(|i| if let TypeRef::Memory(t) = i.ty { Some(t) } else { None }).chain(memories.iter().copied()).map(|t| t.shared).collect();
    for (_, b) in &bodies {
        let mut x = (vec![], vec![], false, vec![], vec![], false);
        for op in b.get_operators_reader().unwrap() {
            let op = op.unwrap();
            look(&op, &mut plan);
            match op {
                O::MemoryGrow { .. } => grows = true,
                O::MemoryAtomicWait32 { memarg } | O::MemoryAtomicWait64 { memarg } => plan.waits |= shared[crate::body::target(&memarg) as usize],
                O::MemoryAtomicNotify { memarg } => plan.waits |= seen && shared[crate::body::target(&memarg) as usize],
                O::Call { function_index } => x.0.push(function_index),
                O::CallIndirect { type_index, table_index } => { x.1.push(type_index); called.insert((type_index, table_index)); }
                O::CallRef { type_index } => x.1.push(type_index),
                O::Throw { .. } | O::ThrowRef | O::Rethrow { .. } => x.2 = true,
                O::TryTable { .. } | O::Try { .. } => x.5 = true,
                O::ReturnCall { function_index } => x.3.push(function_index),
                O::ReturnCallIndirect { type_index, table_index } => { x.4.push(type_index); called.insert((type_index, table_index)); circle.insert(table_index); }
                O::ReturnCallRef { type_index } => x.4.push(type_index),
                O::TableGet { table } | O::TableSet { table } | O::TableGrow { table } | O::TableFill { table } => { touched_tables.insert(table); }
                O::TableInit { table, .. } => { filled_tables.insert(table); }
                O::TableCopy { dst_table, src_table } => { filled_tables.insert(dst_table); copies.push((dst_table, src_table)); }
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
    for t in &tables {
        say(&ValType::Ref(t.ty.element_type));
        // A table of them is an array, also when the module has none.
        use wasmparser::AbstractHeapType as H;
        if let HeapType::Abstract { ty: H::Any | H::Eq | H::I31 | H::Struct | H::Array | H::None, .. } = t.ty.element_type.heap_type() { plan.objects = true }
    }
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
                for t in plan.tags.clone() {
            let CompositeInnerType::Func(f) = &types[types.core_type_at_in_module(t)].composite_type.inner else { unreachable!() };
            if f.params().iter().any(|t| matches!(t, ValType::Ref(r) if plan.kind(r.heap_type()) == Kind::Exception)) { fail("an exception that carries another one is not known here") }
            let low: Vec<(V, bool)> = f.params().iter().flat_map(|&t| { let refs = plan.references(StorageType::Val(t)); plan.low(t).into_iter().enumerate().map(|(k, v)| (v, refs.contains(&k))).collect::<Vec<_>>() }).collect();
            let mut used = vec![false; plan.payload.len()];
            let mut slots = vec![];
            for (t, reference) in low {
                let s = match (0..plan.payload.len()).find(|&s| !used[s] && plan.payload[s] == t && plan.payload_references[s] == reference) { Some(s) => s, None => { plan.payload.push(t); plan.payload_references.push(reference); used.push(false); plan.payload.len() - 1 } };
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
    let exception = |t: ValType| matches!(t, ValType::Ref(r) if plan.kind(r.heap_type()) == Kind::Exception);
    plan.keeps = globals.iter().any(|g| exception(g.ty.content_type)) || plan.list.iter().any(|t| match &t.shape { Shape::Struct(f, _) => f.iter().any(|f| matches!(f.storage, StorageType::Val(t) if exception(t))), _ => false });

    let mut import_functions = vec![];
    for i in &imports { if let TypeRef::Func(_) = i.ty { plan.signatures.push(import_type(&i.ty)); import_functions.push(i) } }
    plan.imported = plan.signatures.len() as u32;
    plan.signatures.extend(&defined);
    if options.hide {
        // What only another module could use, before wasm-merge made one of both.
        let kind = |t: &ValType| if let ValType::Ref(r) = t { Some(plan.kind(r.heap_type())) } else { None };
        let given: Vec<ValType> = imports.iter().filter_map(|i| if let TypeRef::Global(g) = i.ty { Some(g.content_type) } else { None }).chain(globals.iter().map(|g| g.ty.content_type)).collect();
        let lists: Vec<wasmparser::RefType> = imports.iter().filter_map(|i| if let TypeRef::Table(t) = i.ty { Some(t.element_type) } else { None }).chain(tables.iter().map(|t| t.ty.element_type)).collect();
        exports.retain(|e| match e.kind {
            ExternalKind::Func => { let f = types[types.core_type_at_in_module(plan.signatures[e.index as usize])].composite_type.unwrap_func(); !f.params().iter().chain(f.results()).any(|t| kind(t) == Some(Kind::Exception)) }
            ExternalKind::Global => kind(&given[e.index as usize]) != Some(Kind::Exception),
            ExternalKind::Table => matches!(plan.kind(lists[e.index as usize].heap_type()), Kind::Function | Kind::Extern),
            _ => true,
        });
    }
    // guest.again throws the last exception that nobody caught once more, and guest_words catches it and gives the place of its words. The core does that where it knows exceptions. Here the module does it alone, and the import takes the place of the words.
    let is = |t: u32, gives: bool| matches!(&types[types.core_type_at_in_module(t)].composite_type.inner, CompositeInnerType::Func(f) if f.params().is_empty() && f.results().iter().eq(gives.then_some(&ValType::I32)));
    let again = import_functions.iter().position(|i| i.module == "guest" && i.name == "again").filter(|&f| is(plan.signatures[f], false))
        .and_then(|f| exports.iter().find(|e| e.kind == ExternalKind::Func && e.name == "guest_words" && is(plan.signatures[e.index as usize], true)).map(|e| (f as u32, e.index)));
    let low = |plan: &Plan, t: &u32| plan.list[*t as usize].low;
    plan.facts = vec![Facts::default(); plan.imported as usize];
    if let Some((f, _)) = again { plan.facts[f as usize].throws = true }
    for (k, x) in raw.iter().enumerate() {
        let me = plan.imported + k as u32;
        let f = Facts { calls: x.0.clone(), indirect: x.1.iter().map(|t| low(&plan, t)).collect(), throws: x.2, tails: x.3.iter().copied().filter(|&f| f != me).collect(), indirect_tails: x.4.iter().map(|t| low(&plan, t)).collect(), selves: x.3.contains(&me), tries: x.5 };
        plan.facts.push(f);
    }
    funcs.sort(); funcs.dedup();
    for f in funcs { plan.slot(f); }
    if !plan.objects && called.iter().any(|&(t, _)| plan.mistaken(t, plan.list[t as usize].low)) { return None }
    plan.look();
    for f in 0..plan.facts.len() { if plan.escapes[f] { for t in plan.facts[f].tails.clone() { plan.slot(t); } } }

    let mut m = Made { first_global: 0, first: 0, functions: vec![], globals: vec![], more: vec![], names: HashMap::new(), tag: None, payload: vec![None; plan.payload.len()], arguments: HashMap::new(), tail: None, bounces: vec![], twins: HashMap::new(), tables: vec![], table_names: HashMap::new(), first_table: 0, types_at: 0, elements: vec![], wasm, vectors: None, element_shift: 0, game: HashMap::new(), in_tables: HashMap::new(), inside: None, words: None, plan };
    let objects = m.plan.objects;
    m.first = plan_imports(&m) + defined.len() as u32;
    let roots = m.plan.imported;
    m.functions = (0..m.plan.signatures.len() as u32).map(|f| if f < m.plan.imported { f } else { f + own_imports(&m.plan) }).collect();

    // Imports, and functions in front of those that take or give what the game sees otherwise than the module.
    let mut section: Vec<(&str, &str, EntityType)> = vec![];
    let signature = |m: &mut Made, t: u32| -> (Vec<V>, Vec<V>, u32) {
        let CompositeInnerType::Func(f) = &types[types.core_type_at_in_module(t)].composite_type.inner else { unreachable!() };
        let (p, r): (Vec<V>, Vec<V>) = (f.params().iter().flat_map(|&t| m.plan.host(t)).collect(), f.results().iter().flat_map(|&t| m.plan.host(t)).collect());
        let i = m.plan.add_type(p.clone(), r.clone());
        (p, r, i)
    };
    let mut import_globals = vec![];
    let mut memory_imports = 0;
    for i in &imports {
        match i.ty {
            TypeRef::Func(t) => { let mut n = signature(&mut m, t).2; if matches!(again, Some((f, _)) if import_functions[f as usize].name == i.name && i.module == "guest") { n = m.plan.add_type(vec![V::I32], vec![]) } section.push((i.module, i.name, EntityType::Function(n))); }
            TypeRef::Global(g) => {
                let [host] = m.plan.host(g.content_type)[..] else { fail("an imported global with a vector is not known here yet") };
                section.push((i.module, i.name, GlobalType { val_type: host, mutable: g.mutable, shared: false }.into()));
                import_globals.push((g, host));
            }
            TypeRef::Memory(t) => { section.push((i.module, i.name, whole_memory(0, None).into())); memories.insert(memory_imports, t); memory_imports += 1 }
            TypeRef::Table(t) => { section.push((i.module, i.name, table_type(&m.plan, t).into())); m.plan.tables.push(Table { ty: t, to: Some(m.plan.tables.len() as u32), array: None }) }
            // Exceptions do not come in, so one that is imported is as good as an own one.
            TypeRef::Tag(_) => {}
            _ => fail("this kind of import is not known here"),
        }
    }
    let table_imports = m.plan.tables.len() as u32;
    if objects { let t = m.plan.add_type(vec![V::I32; 3], vec![V::I32]); section.push(("lower", "clean", EntityType::Function(t))); let t = m.plan.add_type(vec![V::I32; 2], vec![V::I32]); section.push(("lower", "whole", EntityType::Function(t))); }
    if m.plan.boxes { let (a, b) = (m.plan.add_type(vec![V::I32], vec![V::Ref(Ref::EXTERNREF)]), m.plan.add_type(vec![V::Ref(Ref::EXTERNREF)], vec![V::I32])); section.push(("lower", "box", EntityType::Function(a))); section.push(("lower", "unbox", EntityType::Function(b))); }
    if m.plan.waits { let t = m.plan.add_type(vec![V::I32, V::I64, V::I32, V::I32], vec![V::I32]); section.push(("lower", "wait", EntityType::Function(t))); let f = m.plan.imported + own_imports(&m.plan) - 1; m.names.insert("wait".to_string(), f); }

    // One memory for all. The one that the game sees comes first, so that its places stay as they are. Behind each is room for what it may grow to, and at the end stand the objects. Without them the last memory grows as before.
    m.first_global = import_globals.len() as u32;
    let seen: Vec<u32> = (0..memory_imports as u32).chain(exports.iter().filter(|e| e.kind == ExternalKind::Memory).map(|e| e.index)).collect();
    if seen.iter().any(|&k| k != seen[0]) && (!options.hide || memory_imports > 1) { fail("the game cannot see two memories of one module") }
    let mut order: Vec<usize> = (0..memories.len()).collect();
    if let Some(&k) = seen.first() { order.retain(|&x| x != k as usize); order.insert(0, k as usize) }
    let native = !objects && memories.len() == 1 && memories[0].page_size_log2.is_none_or(|p| p == 16);
    if native && memories[0].initial > 65536 || tables.iter().any(|t| t.ty.initial > u32::MAX as u64) { fail("more than 4 GB cannot be here") }
    m.plan.memories = memories.iter().map(|&ty| Memory { ty, base: 0, limit: None, most: 0, last: false }).collect();
    let room = if options.room > 0 { options.room } else if !grows { 0 } else if objects { 64 } else { 512 };
    let (mut next, mut needed) = (0u64, 0u64);
    for (n, &k) in order.iter().enumerate() {
        let last = !objects && n == order.len() - 1;
        let p = &m.plan.memories[k];
        let (page, first) = (p.page(), p.bytes());
        let most = p.ty.maximum.unwrap_or(u64::MAX).min(u64::MAX >> page) << page;
        let most = if last { most.min((65535 << 16) - next) } else { most.min(room << 16).max(first) };
        if next + first > 65535 << 16 && !native { fail("its memories have more than 4 GB together") }
        let limit = if native { None } else { Some(m.global(V::I32, true, I::I32Const(first as i32))) };
        let p = &mut m.plan.memories[k];
        (p.base, p.limit, p.most, p.last) = (next as u32, limit, most, last);
        needed = next + first;
        next = (next + most + 0xffff) >> 16 << 16;
    }
    if objects { m.plan.base = u32::try_from(next + (64 << 20)).map_or_else(|_| fail("no room is left for objects"), |_| next as u32) }

    // Tables: those that only calls read stay tables of functions.
    // Tables that the game can change, and those that the module copies from or to them. "new" of stacks-1 looks into the first table.
    let mut outer_tables: HashSet<u32> = exports.iter().filter(|e| e.kind == ExternalKind::Table).map(|e| e.index).chain(0..table_imports).collect();
    if import_functions.iter().any(|i| i.module == "stacks-1") { outer_tables.insert(0); }
    loop {
        let before = outer_tables.len();
        for &(a, b) in &copies { if outer_tables.contains(&a) || outer_tables.contains(&b) { outer_tables.extend([a, b]) } }
        if outer_tables.len() == before { break }
    }
    let mut new_tables = vec![];
    for (k, t) in tables.iter().enumerate() {
        let old = table_imports + k as u32;
        let kind = m.plan.kind(t.ty.element_type.heap_type());
        let mistaken = kind == Kind::Function && objects && called.iter().any(|&(x, t)| t == old && m.plan.mistaken(x, m.plan.list[x as usize].low));
        // "new" of stacks-1 looks into the first table.
        let exported = outer_tables.contains(&old);
        let plain = kind == Kind::Function && (exported || !touched_tables.contains(&old)) && !mistaken || kind == Kind::Extern && (exported || !objects) || !m.plan.functions;
        if kind == Kind::Exception { fail("a table of exceptions is not known here yet") }
        if plain { m.plan.tables.push(Table { ty: t.ty, to: Some(table_imports + new_tables.len() as u32), array: None }); new_tables.push(t) }
        else if !objects { m.plan.tables.push(Table { ty: t.ty, to: Some(table_imports + new_tables.len() as u32), array: None }); new_tables.push(t) }
        else { let g = m.global(V::I32, true, I::I32Const(-1)); m.plan.tables.push(Table { ty: t.ty, to: None, array: Some(g) }) }
    }
    m.first_table = table_imports + new_tables.len() as u32;
    let filled: Vec<(u32, &wasmparser::Table)> = new_tables.iter().enumerate().filter(|x| matches!(x.1.init, TableInit::Expr(_))).map(|(k, &t)| (table_imports + k as u32, t)).collect();
    m.element_shift = filled.len() as u32;
    let easy = |e: &wasmparser::ConstExpr| counted(e).is_some() || { let mut r = e.get_operators_reader().into_iter().map(|o| o.unwrap()); matches!(r.next(), Some(O::GlobalGet { global_index }) if (global_index as usize) < import_globals.len() && import_globals[global_index as usize].1 == V::I32) && matches!(r.next(), Some(O::End)) };
    // Tail calls that may go in a circle have tables of their own, with the inner parts of the functions. Not where the module writes while it runs.
    for e in &elements { if let ElementKind::Active { table_index, offset_expr } = &e.kind {
        // Or where a function of the game stands.
        let given = matches!(&e.items, ElementItems::Expressions(_, r) if r.clone().into_iter().any(|x| matches!(known(x.unwrap().get_operators_reader().into_iter().map(|o| o.unwrap()).collect(), &globals, import_globals.len())[0], O::GlobalGet { .. })));
        if given || !easy(offset_expr) { filled_tables.insert(table_index.unwrap_or(0)); }
    } }
    for (k, t) in tables.iter().enumerate() { if let TableInit::Expr(e) = &t.init { if !matches!(e.get_operators_reader().into_iter().next(), Some(Ok(O::RefNull { .. }))) { filled_tables.insert(table_imports + k as u32); } } }
    if m.plan.escapes.contains(&true) { for t in circle { if let (Some(n), false) = (m.plan.tables[t as usize].to, touched_tables.contains(&t) || filled_tables.contains(&t) || t < table_imports || outer_tables.contains(&t)) { m.tables.push(Ref::FUNCREF); m.twins.insert(n, m.first_table + m.tables.len() as u32 - 1); } } }

    // Globals: a first value that is one number stays, and the rest is counted at the start.
    for (k, (g, host)) in import_globals.iter().enumerate() {
        let low = m.plan.low(g.content_type);
        let outer = g.mutable && low != [*host];
        let to = if low == [*host] || outer { vec![k as u32] } else {
            let t = m.global(low[0], true, I::I32Const(-1));
            vec![t]
        };
        m.plan.globals.push(Global { ty: g.content_type, to, imported: true, outer });
    }
    let mut init = vec![];
    let mut late_functions = vec![];
    for g in &globals {
        let low = m.plan.low(g.ty.content_type);
        let me = m.plan.globals.len();
        if g.ty.mutable && matches!(g.ty.content_type, ValType::Ref(_)) && exports.iter().any(|e| e.kind == ExternalKind::Global && e.index as usize == me) {
            let host = m.plan.host(g.ty.content_type)[0];
            if low != [host] {
                let to = vec![m.global(host, true, zero(host))];
                init.push((me, g.init_expr.clone()));
                m.plan.globals.push(Global { ty: g.ty.content_type, to, imported: false, outer: true });
                continue
            }
        }
        let ops: Vec<O> = g.init_expr.get_operators_reader().into_iter().map(|o| o.unwrap()).collect();
        let simple = ops.len() == 2 && low.len() == 1 && match ops[0] { O::GlobalGet { global_index } => (global_index as usize) < import_globals.len() && m.plan.globals[global_index as usize].to[0] < m.first_global, O::RefFunc { .. } | O::RefNull { .. } => true, O::I32Const { .. } | O::I64Const { .. } | O::F32Const { .. } | O::F64Const { .. } => true, _ => false };
        let vector = if let (O::V128Const { value }, 2) = (&ops[0], ops.len()) { Some(*value.bytes()) } else { None };
        let simple = simple || vector.is_some();
        // No object is -1, for 0 is a function or a place. No exception is 0.
        let none = |t: V| if t == V::I32 && matches!(g.ty.content_type, ValType::Ref(r) if m.plan.kind(r.heap_type()) != Kind::Exception) { I::I32Const(-1) } else { zero(t) };
        let first = if vector.is_some() { I::I64Const(0) } else if simple {
            match ops[0] { O::RefFunc { function_index } => if low[0] == V::I32 { I::I32Const(m.plan.slots[&function_index] as i32) } else { late_functions.push((m.globals.len(), function_index)); I::RefFunc(m.functions[function_index as usize]) }, O::RefNull { .. } => none(low[0]), O::GlobalGet { global_index } => I::GlobalGet(global_index), O::I32Const { value } => I::I32Const(value), O::I64Const { value } => I::I64Const(value), O::F32Const { value } => I::F32Const(value.into()), O::F64Const { value } => I::F64Const(value.into()), _ => unreachable!() }
        } else { none(low[0]) };
        let mut to = vec![];
        for (j, &t) in low.iter().enumerate() { let f = if let Some(b) = vector { I::I64Const(i64::from_le_bytes(b[8 * j..8 * j + 8].try_into().unwrap())) } else if j == 0 { first.clone() } else { zero(t) }; to.push(m.global(t, g.ty.mutable || !simple, f)) }
        if !simple { init.push((m.plan.globals.len(), g.init_expr.clone())) }
        m.plan.globals.push(Global { ty: g.ty.content_type, to, imported: false, outer: false });
    }
    for e in &exports {
        if e.kind != ExternalKind::Global { continue }
        let g = &m.plan.globals[e.index as usize];
        if g.outer || !matches!(g.ty, ValType::Ref(_)) { continue }
        let host = m.plan.host(g.ty)[0];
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
                    let refs: Vec<u32> = f.iter().flat_map(|f| m.plan.references(f.storage).into_iter().map(|k| f.at + f.slots[..k].iter().map(|&t| bytes(t)).sum::<u32>())).collect();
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
    let marks = if objects {
        let number = m.plan.add_type(vec![], vec![V::I32]);
        let marks = m.reserve(number);
        m.collector(roots, marks, &[("base", m.plan.base), ("heap", heap)]);
        Some(marks)
    } else { None };

    // The type of each value, twice for a vector.
    let flat = |m: &Made, t: &[ValType]| -> Vec<ValType> { t.iter().flat_map(|&t| vec![t; m.plan.low(t).len()]).collect() };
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
        let from = first + locals.len() as u32 - 1;
        for k in 0..r.len() { code.push(I::LocalGet(from - k as u32)); convert(m, code, r[k], h[k], old[k], out) }
    };
    if let Some((f, words)) = again {
        let last = m.global(V::I32, true, I::I32Const(0));
        let tag = m.tag();
        m.words = Some((f, words, last));
        let w = m.small(&[], &[], &[], vec![I::GlobalGet(last), I::GlobalSet(tag)]);
        m.functions[f as usize] = w;
    }
    for f in 0..m.plan.imported {
        if matches!(again, Some((a, _)) if a == f) { continue }
        let t = m.plan.signatures[f as usize];
        let CompositeInnerType::Func(old) = &types[types.core_type_at_in_module(t)].composite_type.inner else { unreachable!() };
        let (hp, hr, _) = signature(&mut m, t);
        let l = m.plan.list[t as usize].low;
        let (p, r) = m.plan.types[l as usize].clone();
        let of_stacks = |name: &str| objects && import_functions[f as usize].module == "stacks-1" && import_functions[f as usize].name == name;
        if of_stacks("new") && l == signature(&mut m, t).2 {
            // 32 stacks count as a page of objects. Otherwise those that nobody has any more would wait long for a collection.
            let made = m.global(V::I32, true, I::I32Const(0));
            let taken = |offset| crate::body::mem(offset, 2);
            let base = m.plan.base as i32;
            m.functions[f as usize] = m.small(&p, &r, &[], vec![I::GlobalGet(made), I::I32Const(1), I::I32Add, I::GlobalSet(made), I::I32Const(base), I::I32Const(base), I::I32Load(taken(132)), I::GlobalGet(made), I::I32Const(31), I::I32And, I::I32Eqz, I::I32Add, I::I32Store(taken(132)), I::LocalGet(0), I::LocalGet(1), I::Call(f)]);
            continue
        }
        if p == hp && r == hr { continue }
        let w = m.reserve(l);
        let mut code = vec![];
        let op = flat(&m, old.params());
        for k in 0..p.len() {
            code.push(I::LocalGet(k as u32));
            if of_stacks("own") && k == 1 && hp[1] != p[1] { let o = m.runtime("owner"); code.push(I::Call(o)) } else { convert(&mut m, &mut code, p[k], hp[k], op[k], true) }
        }
        code.push(I::Call(f));
        let mut locals = vec![];
        let or = flat(&m, old.results());
        results(&mut m, &mut code, &r, &hr, &or, false, &mut locals, p.len() as u32);
        m.put(w, plain(&locals, code));
        m.functions[f as usize] = w;
    }

    // What the game calls. It may have other types than the function inside, and an exception that comes out of it is a trap.
    // A function in a table that the game sees is called by the module too, and then the exception goes on. So a global says whether the module runs already. After a trap it still says so, until the game calls an exported function. Neither runs with an exception on the way, so what a trap left of one goes.
    let wrap = |m: &mut Made<'w>, f: u32, table: bool| -> u32 {
        if let Some(&w) = m.game.get(&(f, table)) { return w }
        let t = m.plan.signatures[f as usize];
        let CompositeInnerType::Func(old) = &types[types.core_type_at_in_module(t)].composite_type.inner else { unreachable!() };
        let (hp, hr, h) = signature(m, t);
        let (p, r) = m.plan.types[m.plan.list[t as usize].low as usize].clone();
        let throws = m.plan.throws[f as usize];
        let w = if p == hp && r == hr && !throws { m.functions[f as usize] } else {
            let w = m.reserve(h);
            let mut c = vec![];
            let op = flat(m, old.params());
            for k in 0..p.len() { c.push(I::LocalGet(k as u32)); convert(m, &mut c, p[k], hp[k], op[k], false) }
            let was = p.len() as u32;
            let (tag, inside) = if throws { (m.tag(), m.inside()) } else { (0, 0) };
            if throws {
                c.extend([I::GlobalGet(inside), I::LocalSet(was), I::I32Const(1), I::GlobalSet(inside)]);
                c.extend([I::I32Const(0), I::GlobalSet(tag)]);
            }
            c.push(I::Call(m.functions[f as usize]));
            if throws {
                c.extend([I::LocalGet(was), I::GlobalSet(inside), I::GlobalGet(tag)]);
                if table { c.extend([I::I32Eqz, I::LocalGet(was), I::I32Or, I::I32Eqz]) }
                c.push(I::If(wasm_encoder::BlockType::Empty));
                if let Some((_, _, last)) = m.words { c.extend([I::GlobalGet(tag), I::GlobalSet(last)]) }
                c.extend([I::I32Const(0), I::GlobalSet(tag), I::Call(m.uncaught()), I::Unreachable, I::End]);
            }
            let mut locals = if throws { vec![V::I32] } else { vec![] };
            let or = flat(m, old.results());
            results(m, &mut c, &r, &hr, &or, true, &mut locals, p.len() as u32);
            m.put(w, plain(&locals, c));
            w
        };
        m.game.insert((f, table), w);
        w
    };
    let seen_tables = table_imports > 0 || exports.iter().any(|e| e.kind == ExternalKind::Table);
    for f in m.plan.slot_list.clone() {
        let t = m.plan.signatures[f as usize];
        let l = m.plan.list[t as usize].low;
        if seen_tables && m.plan.throws[f as usize] && f >= m.plan.imported && signature(&mut m, t).2 == l { let w = wrap(&mut m, f, true); m.in_tables.insert(f, w); }
    }

    for (g, f) in late_functions { if let Some(&w) = m.in_tables.get(&f) { m.globals[g].2 = I::RefFunc(w) } }

    // The functions. One whose tail calls may go in a circle has an outer part that goes on until one ends.
    let direct = m.functions.clone();
    let mut inner = m.functions.clone();
    let mut code = CodeSection::new();
    let mut section_functions = FunctionSection::new();
    let mut made = vec![];
    let mut old_places: HashMap<u32, Vec<(u32, u64)>> = HashMap::new();
    for (k, (f, b)) in bodies.into_iter().enumerate() {
        let me = m.plan.imported + k as u32;
        let l = m.plan.list[defined[k] as usize].low;
        section_functions.function(l);
        let mut v = f.into_validator(allocations);
        let (body, places) = Body::new(&mut m, Some(end.as_ref()), me).run(&b, &mut v, l, defined[k]);
        allocations = v.into_allocations();
        if m.plan.escapes[me as usize] {
            let i = m.reserve(l);
            m.put(i, body);
            inner[me as usize] = i;
            made.push(None);
        } else { made.push(Some(body)) }
        old_places.insert(inner[me as usize], places);
    }

    // What goes on with a tail call, for each list of results. It has the arguments of 32 bits as its own, because any of them may be a reference: a call can stand still before the next function begins, and the game's collector looks into its variables, not into these globals.
    let held: Vec<u32> = (0..).map_while(|k| m.arguments.get(&(V::I32, k)).copied()).collect();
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
                for k in 0..bp.len() { let g = m.argument(&bp, k); c.push(match held.iter().position(|&h| h == g) { Some(h) => I::LocalGet(h as u32), None => I::GlobalGet(g) }) }
                c.extend([I::GlobalGet(to), I::I32Const(1), I::I32Sub, I::I32Const(0), I::GlobalSet(to), I::CallIndirect { type_index: t, table_index: table }, I::GlobalGet(to), I::I32Eqz, I::BrIf(2)]);
                c.extend(r.iter().map(|_| I::Drop));
                for (k, &g) in held.iter().enumerate() { c.extend([I::GlobalGet(g), I::LocalSet(k as u32)]) }
                c.extend([I::Br(1), I::End]);
            }
            c.extend([I::Unreachable, I::End, I::Unreachable]);
            let b = m.small(&vec![V::I32; held.len()], &r, &[], c);
            bouncers.insert(r.clone(), b);
            b
        } };
        // A trap may have left the number of a function.
        let mut c: Vec<I> = vec![I::I32Const(0), I::GlobalSet(to)];
        c.extend((0..p.len() as u32).map(I::LocalGet));
        c.extend([I::Call(inner[me as usize]), I::GlobalGet(to), I::I32Eqz, I::BrIf(0)]);
        c.extend(r.iter().map(|_| I::Drop));
        c.extend(held.iter().map(|&g| I::GlobalGet(g)));
        c.push(I::Call(b));
        *f = Some(plain(&[], c));
    }

    // Before the start function: what needs code.
    let mut first = vec![];
    for (k, (g, host)) in import_globals.iter().enumerate() {
        let low = m.plan.low(g.content_type);
        if low == [*host] || m.plan.globals[k].outer { continue }
        first.push(I::GlobalGet(k as u32));
        convert(&mut m, &mut first, low[0], *host, g.content_type, false);
        first.push(I::GlobalSet(m.plan.globals[k].to[0]));
    }
    let late_tables: Vec<(u32, u64, Option<wasmparser::ConstExpr>, i32)> = tables.iter().enumerate().filter_map(|(k, t)| { let x = &m.plan.tables[table_imports as usize + k]; x.array.map(|g| (g, t.ty.initial, if let TableInit::Expr(e) = &t.init { Some(e.clone()) } else { None }, if m.plan.is_reference(StorageType::Val(ValType::Ref(t.ty.element_type))) { 2i32 } else { 3 })) }).collect();
    let listed = std::mem::take(&mut m.elements);
    let fill = if objects { m.names["fill2"] } else { 0 };
    let range = if objects { m.names["range"] } else { 0 };
    let mut b = Body::new(&mut m, None, u32::MAX);
    b.out = first;
    let mut b = b;
    for (g, e) in &init { b.constant(e); b.set_globals(*g) }
    for (g, n, e, kind) in &late_tables {
        b.list(*g, *kind, *n as u32);
        let Some(e) = e else { continue };
        b.out.extend([I::GlobalGet(*g), I::I32Const(9), I::I32Add]);
        b.constant(e);
        b.out.extend([I::I32Const(*n as i32), I::Call(fill)]);
    }
    for (k, e) in &listed {
        let g = b.segment_global(*k);
        let (n, reference) = match &e.items { ElementItems::Functions(r) => (r.count(), false), ElementItems::Expressions(t, r) => (r.count(), b.is_reference(*t)) };
        b.list(g, if reference { 2 } else { 3 }, n);
        match &e.items {
            ElementItems::Functions(r) => for (j, f) in r.clone().into_iter().enumerate() { let s = b.slot(f.unwrap()); b.out.extend([I::GlobalGet(g), I::I32Const(s as i32), I::I32Store(mem(9 + 4 * j as u32, 2))]) },
            ElementItems::Expressions(_, r) => for (j, e) in r.clone().into_iter().enumerate() { b.constant(&e.unwrap()); let l = b.held(); b.out.extend([I::GlobalGet(g), I::LocalGet(l), I::I32Store(mem(9 + 4 * j as u32, 2))]) },
        }
        if let ElementKind::Active { table_index, offset_expr } = &e.kind {
            let t = b.table_global(table_index.unwrap_or(0));
            b.out.push(I::GlobalGet(t));
            b.constant(offset_expr);
            b.out.extend([I::I32Const(n as i32), I::I32Const(2), I::Call(range), I::GlobalGet(g), I::I32Const(9), I::I32Add, I::I32Const(4 * n as i32), I::MemoryCopy { src_mem: 0, dst_mem: 0 }]);
            b.list(g, 3, 0);
        }
    }
    // Segments whose place only the start knows, or that would write into what stands behind their memory.
    let mut late_elements: HashSet<usize> = HashSet::new();
    for (k, e) in elements.iter().enumerate() {
        let ElementKind::Active { table_index, offset_expr } = &e.kind else { continue };
        if b.is_segment(k as u32) || easy(offset_expr) { continue }
        late_elements.insert(k);
        let n = match &e.items { ElementItems::Functions(r) => r.count(), ElementItems::Expressions(_, r) => r.count() };
        b.constant(offset_expr);
        b.out.extend([I::I32Const(0), I::I32Const(n as i32)]);
        b.emit(&O::TableInit { elem_index: k as u32, table: table_index.unwrap_or(0) });
        b.emit(&O::ElemDrop { elem_index: k as u32 });
    }
    let mut late_data: HashSet<usize> = HashSet::new();
    for (k, x) in data.iter().enumerate() {
        let wasmparser::DataKind::Active { memory_index, offset_expr } = &x.kind else { continue };
        if b.fits(*memory_index, counted(offset_expr), x.data.len() as u64) || native && easy(offset_expr) { continue }
        late_data.insert(k);
        b.constant(offset_expr);
        b.out.extend([I::I32Const(0), I::I32Const(x.data.len() as i32)]);
        b.emit(&O::MemoryInit { data_index: k as u32, mem: *memory_index });
        b.emit(&O::DataDrop { data_index: k as u32 });
    }
    for g in b.shown() { b.show(g) }
    let (out, locals) = (std::mem::take(&mut b.out), std::mem::take(&mut b.new));
    drop(b);
    let begin = if out.is_empty() { start.map(|s| direct[s as usize]).filter(|_| !m.plan.throws[start.unwrap() as usize]) } else { None }.or_else(|| if out.is_empty() && start.is_none() { None } else {
        let mut c = out;
        if let Some(s) = start { c.push(I::Call(direct[s as usize])); if m.plan.throws[s as usize] { let (t, u) = (m.tag(), m.uncaught()); c.extend([I::GlobalGet(t), I::If(wasm_encoder::BlockType::Empty), I::Call(u), I::Unreachable, I::End]) } }
        Some(m.small(&[], &[], &locals, c))
    });

    if let Some(f) = marks {
        let mut c = vec![];
        let mut list: Vec<u32> = vec![];
        for g in &m.plan.globals { if !g.outer { list.extend(m.plan.references(StorageType::Val(g.ty)).into_iter().map(|k| g.to[k])) } }
        list.extend(m.plan.tables.iter().filter_map(|t| t.array));
        list.extend(m.plan.segments.values());
        list.sort();
        // They stand in a row for the game, which cannot see them.
        if list.len() > ((TYPES - BUFFERS) / 4) as usize { fail("it has more than 65,536 variables with objects") }
        for (k, g) in list.iter().enumerate() { c.extend([I::I32Const((m.plan.base + BUFFERS) as i32 + 4 * k as i32), I::GlobalGet(*g), I::I32Store(mem(0, 2))]) }
        c.push(I::I32Const(list.len() as i32));
        m.put(f, plain(&[], c));
    }

    let mut export_section = ExportSection::new();
    for e in &exports {
        let index = match e.kind {
            ExternalKind::Func => wrap(&mut m, e.index, false),
            ExternalKind::Global => m.plan.shown.get(&e.index).copied().unwrap_or(m.plan.globals[e.index as usize].to[0]),
            ExternalKind::Table => m.plan.tables[e.index as usize].to.unwrap_or_else(|| fail("an exported table of objects is not known here")),
            ExternalKind::Memory => { if e.index != seen[0] { continue } 0 }
            _ => continue,
        };
        export_section.export(e.name, match e.kind { ExternalKind::Func => ExportKind::Func, ExternalKind::Global => ExportKind::Global, ExternalKind::Table => ExportKind::Table, _ => ExportKind::Memory }, index);
    }

    // The game can make an array for a function that takes one.
    if objects && exports.iter().any(|e| e.kind == ExternalKind::Func && matches!(&types[types.core_type_at_in_module(m.plan.signatures[e.index as usize])].composite_type.inner, CompositeInnerType::Func(f) if f.params().iter().any(|t| matches!(t, ValType::Ref(r) if m.plan.kind(r.heap_type()) == Kind::Object)))) { export_section.export("lower.array", ExportKind::Func, m.names["game_array"]); export_section.export("lower.in", ExportKind::Func, m.names["in"]); }

    let game = m.plan.slot_list.clone();
    let game: Option<Vec<u32>> = m.table_names.contains_key("shown").then(|| game.iter().map(|&f| wrap(&mut m, f, true)).collect());

    if objects { for one in ["collect", "slow", "hold", "release"] { export_section.export(&format!("lower.{one}"), ExportKind::Func, m.names[one]); } }

    // Everything is known now.
    let mut out = Module::new();
    let mut s = ElementSection::new();
    // The first value of a table is a segment before all others.
    for (k, x) in &filled {
        let TableInit::Expr(e) = &x.init else { unreachable!() };
        let ops: Vec<O> = e.get_operators_reader().into_iter().map(|o| o.unwrap()).collect();
        if x.ty.initial > 100000 { fail("a table with more than 100,000 first values is not known here") }
        // A global of its own that never changes has a value that is known here.
        let ops = known(ops, &globals, import_globals.len());
        let value = match ops[0] { O::RefFunc { function_index } => ConstExpr::ref_func(m.in_tables.get(&function_index).copied().unwrap_or(direct[function_index as usize])), O::GlobalGet { global_index } => ConstExpr::global_get(global_index), O::RefNull { .. } => ConstExpr::ref_null(if m.plan.kind(x.ty.element_type.heap_type()) == Kind::Function { NewHeap::FUNC } else { NewHeap::EXTERN }), _ => fail("this first value of a table is not known here") };
        let V::Ref(t) = m.plan.host(ValType::Ref(x.ty.element_type))[0] else { unreachable!() };
        s.active(Some(*k), &ConstExpr::i32_const(0), Elements::Expressions(Ref { nullable: true, ..t }, vec![value; x.ty.initial as usize].into()));
    }
    for (k, e) in elements.iter().enumerate() {
        let gone = m.plan.segments.contains_key(&(k as u32));
        let to = |f: u32| m.in_tables.get(&f).copied().unwrap_or(direct[f as usize]);
        let mut expressions = vec![];
        let list: Option<Vec<u32>> = match &e.items { ElementItems::Functions(r) => Some(r.clone().into_iter().map(|f| to(f.unwrap())).collect()), ElementItems::Expressions(t, r) => {
            let kind = m.plan.kind(t.heap_type());
            if !gone { for x in r.clone() { let ops: Vec<O> = x.unwrap().get_operators_reader().into_iter().map(|o| o.unwrap()).collect(); let ops = known(ops, &globals, import_globals.len()); expressions.push(match ops[0] { O::RefFunc { function_index } => ConstExpr::ref_func(to(function_index)), O::RefNull { .. } => ConstExpr::ref_null(if kind == Kind::Function { NewHeap::FUNC } else { NewHeap::EXTERN }), O::GlobalGet { global_index } => ConstExpr::global_get(global_index), _ => fail("an element that needs code is not known here yet") }) } }
            None
        } };
        let extern_ = matches!(&e.items, ElementItems::Expressions(t, _) if m.plan.kind(t.heap_type()) == Kind::Extern);
        let items = if gone { Elements::Functions(Cow::Owned(vec![])) } else { match list { Some(l) => Elements::Functions(Cow::Owned(l)), None => Elements::Expressions(if extern_ { Ref::EXTERNREF } else { Ref::FUNCREF }, Cow::Owned(expressions)) } };
        match &e.kind {
            _ if gone || late_elements.contains(&k) => { s.passive(items); }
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
        let part = |f: u32| inner[f as usize];
        let list = match &e.items {
            ElementItems::Functions(r) => Elements::Functions(r.clone().into_iter().map(|f| part(f.unwrap())).collect()),
            ElementItems::Expressions(_, r) => Elements::Expressions(Ref::FUNCREF, r.clone().into_iter().map(|x| {
                let ops = known(x.unwrap().get_operators_reader().into_iter().map(|o| o.unwrap()).collect(), &globals, import_globals.len());
                if let O::RefFunc { function_index } = ops[0] { ConstExpr::ref_func(part(function_index)) } else { ConstExpr::ref_null(wasm_encoder::HeapType::FUNC) }
            }).collect()),
        };
        s.active(Some(t), &constant(&m, offset_expr), list);
    }
    if !m.plan.functions && !m.plan.slot_list.is_empty() { s.declared(Elements::Functions(m.plan.slot_list.iter().map(|&f| m.in_tables.get(&f).copied().unwrap_or(direct[f as usize])).collect())); }
    if let Some(&t) = m.table_names.get("functions") { s.active(Some(t), &ConstExpr::i32_const(0), Elements::Functions(m.plan.slot_list.iter().map(|&f| direct[f as usize]).collect())); }
    if let Some(l) = game { s.active(Some(m.table_names["shown"]), &ConstExpr::i32_const(0), Elements::Functions(l.into())); }
    if let Some(&t) = m.table_names.get("tails") { s.active(Some(t), &ConstExpr::i32_const(0), Elements::Functions(m.plan.slot_list.iter().map(|&f| inner[f as usize]).collect())); }
    let mut all = GlobalSection::new();
    for (t, mutable, first) in &m.globals { all.global(GlobalType { val_type: *t, mutable: *mutable, shared: false }, &expression(first)); }
    let mut t = TypeSection::new();
    for (p, r) in &m.plan.types { t.ty().function(p.iter().copied(), r.iter().copied()); }
    let whole = if objects { whole_memory((heap >> 16) as u64, None) } else if native { let t = memories[0]; whole_memory(t.initial, t.maximum.map(|m| m.min(65536))) } else { whole_memory((needed + 0xffff) >> 16, None) };
    let mut s0 = ImportSection::new();
    for (module, name, t) in section { s0.import(module, name, if let EntityType::Memory(_) = t { whole.into() } else { t }); }
    out.section(&t).section(&s0);
    for (_, f) in made.iter().enumerate() { code.function(f.as_ref().unwrap()); }
    for (t, f) in &m.more { section_functions.function(*t); code.function(f.as_ref().unwrap()); }
    out.section(&section_functions);
    let mut s2 = TableSection::new();
    for t in &new_tables { s2.table(table_type(&m.plan, t.ty)); }
    for (k, t) in m.tables.iter().enumerate() { let handles = m.table_names.get("handles") == Some(&(m.first_table + k as u32)); s2.table(wasm_encoder::TableType { element_type: *t, table64: false, minimum: if handles { 1 } else if let Some((n, _)) = m.twins.iter().find(|x| *x.1 == m.first_table + k as u32) { new_tables[(n - table_imports) as usize].ty.initial } else { m.plan.slot_list.len() as u64 }, maximum: None, shared: false }); }
    if !new_tables.is_empty() || !m.tables.is_empty() { out.section(&s2); }
    let mut s3 = MemorySection::new();
    if memory_imports == 0 && (objects || !memories.is_empty()) { s3.memory(whole); out.section(&s3); }
    out.section(&all).section(&export_section);
    if let Some(function_index) = begin { out.section(&StartSection { function_index }); }
    out.section(&s);
    let mut d = DataSection::new();
    for (k, x) in data.iter().enumerate() {
        match &x.kind { 
            wasmparser::DataKind::Active { memory_index, offset_expr } if !late_data.contains(&k) => {
                let at = match counted(offset_expr) { Some(at) => ConstExpr::i32_const((at.min(u32::MAX as u64) as u32).wrapping_add(m.plan.memories[*memory_index as usize].base) as i32), None => constant(&m, offset_expr) };
                d.active(0, &at, x.data.iter().copied());
            }
            _ => { d.passive(x.data.iter().copied()); }
        }
    }
    if !block.is_empty() { d.active(0, &ConstExpr::i32_const((m.plan.base + TYPES) as i32), block.iter().flat_map(|x| x.to_le_bytes()).collect::<Vec<u8>>()); }
    out.section(&DataCountSection { count: d.len() }).section(&code).section(&d);
    let mut names: std::collections::BTreeMap<u32, String> = m.names.iter().filter(|(n, _)| !old_names.is_empty() || *n == "uncaught_exception").map(|(n, &f)| (f, format!("lower.{n}"))).collect();
    if !names.is_empty() || !old_names.is_empty() {
        for &(f, n) in &old_names { if let Some(&to) = direct.get(f as usize) { names.insert(to, n.to_string()); if inner[f as usize] != to { names.insert(inner[f as usize], n.to_string()); } for table in [false, true] { if let Some(&w) = m.game.get(&(f, table)) { names.insert(w, n.to_string()); } } } }
        let mut map = wasm_encoder::NameMap::new();
        for (f, n) in &names { map.append(*f, n) }
        let mut section = wasm_encoder::NameSection::new();
        section.functions(&map);
        out.section(&section);
    }
    for n in notes { out.section(&wasm_encoder::CustomSection { name: n.name().into(), data: n.data().into() }); }
    let wasm = out.finish();
    let mut places = vec![];
    let mut f = m.functions_before_code();
    for p in Parser::new(0).parse_all(&wasm) { if let Ok(Payload::CodeSectionEntry(b)) = p {
        for &(at, old) in old_places.get(&f).into_iter().flatten() { places.push((b.range().start + at as u64, old)) }
        f += 1;
    } }
    Some(Lowered { wasm, places })
}

/// Notes of a compiler that its part of the game reads, so they stay: of TeaVM, and what a plugin was made with, for a class with [Guest]. Others may name places in the code, which are elsewhere now.
const NOTES: [&str; 2] = ["teavm.", "component-type"];

fn plan_imports(m: &Made) -> u32 { m.plan.imported + own_imports(&m.plan) }
/// The functions that the collector wants from the game.
fn own_imports(p: &Plan) -> u32 { 2 * p.objects as u32 + 2 * p.boxes as u32 + p.waits as u32 }

fn table_type(plan: &Plan, t: wasmparser::TableType) -> wasm_encoder::TableType {
    let [V::Ref(element_type)] = plan.host(ValType::Ref(t.element_type))[..] else { fail("a table of objects that the game has is not known here") };
    wasm_encoder::TableType { element_type: Ref { nullable: true, ..element_type }, table64: false, minimum: t.initial, maximum: t.maximum.filter(|&m| m <= u32::MAX as u64), shared: false }
}

fn expression(i: &I) -> ConstExpr {
    match *i { I::I32Const(x) => ConstExpr::i32_const(x), I::I64Const(x) => ConstExpr::i64_const(x), I::F32Const(x) => ConstExpr::f32_const(x), I::F64Const(x) => ConstExpr::f64_const(x), I::GlobalGet(x) => ConstExpr::global_get(x), I::RefNull(h) => ConstExpr::ref_null(h), I::RefFunc(f) => ConstExpr::ref_func(f), _ => unreachable!() }
}

fn known<'a>(mut ops: Vec<O<'a>>, globals: &[wasmparser::Global<'a>], imported: usize) -> Vec<O<'a>> {
    while let O::GlobalGet { global_index } = ops[0] {
        if (global_index as usize) < imported { break }
        ops = globals[global_index as usize - imported].init_expr.get_operators_reader().into_iter().map(|o| o.unwrap()).collect();
    }
    ops
}

fn constant(m: &Made, e: &wasmparser::ConstExpr) -> ConstExpr {
    if let Some(x) = counted(e) { return ConstExpr::i32_const(x.min(u32::MAX as u64) as u32 as i32) }
    let ops: Vec<O> = e.get_operators_reader().into_iter().map(|o| o.unwrap()).collect();
    match ops[0] { O::GlobalGet { global_index } if m.plan.globals[global_index as usize].imported => ConstExpr::global_get(global_index), _ => fail("a place that is counted is not known here yet") }
}
