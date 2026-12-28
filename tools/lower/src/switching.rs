//! Makes of a module with the instructions of the stack switching proposal one that calls stacks-1, through switching.wat. It has objects and exceptions, whatever it had before.
//! Values go in boxes, and a tag travels as an exception.
use std::collections::HashMap;
use wasm_encoder::reencode::{Error, Reencode, utils};
use wasm_encoder::*;
use wasmparser::{CompositeInnerType, KnownCustom, Operator, Parser, Payload, TypeRef};

const FILE: &[u8] = include_bytes!(concat!(env!("OUT_DIR"), "/switching.wasm"));

const GLUE: &[(&str, &[ValType], &[ValType])] = &[
    ("put i32", &[ValType::I32], &[]), ("put i64", &[ValType::I64], &[]), ("put f32", &[ValType::F32], &[]), ("put f64", &[ValType::F64], &[]),
    ("put v128", &[ValType::V128], &[]), ("put any", &[ANY], &[]), ("put func", &[ValType::FUNCREF], &[]), ("put extern", &[ValType::EXTERNREF], &[]), ("put exn", &[EXN], &[]),
    ("get i32", &[], &[ValType::I32]), ("get i64", &[], &[ValType::I64]), ("get f32", &[], &[ValType::F32]), ("get f64", &[], &[ValType::F64]),
    ("get v128", &[], &[ValType::V128]), ("get any", &[], &[ANY]), ("get func", &[], &[ValType::FUNCREF]), ("get extern", &[], &[ValType::EXTERNREF]), ("get exn", &[], &[EXN]),
    ("new", &[ValType::FUNCREF, ValType::FUNCREF], &[CONT]), ("bind", &[STRUCT], &[CONT]), ("resume", &[STRUCT], &[STRUCT]), ("resume throw", &[STRUCT, EXN], &[STRUCT]),
    ("go", &[STRUCT], &[ValType::I32]), ("f", &[], &[ValType::FUNCREF]), ("exn", &[], &[EXN]), ("cont", &[], &[CONT]), ("switched", &[], &[STRUCT]),
    ("suspend", &[EXN], &[]), ("switch", &[STRUCT, EXN], &[]), ("forward", &[], &[]),
];
const ANY: ValType = abstract_(AbstractHeapType::Any, true);
const EXN: ValType = abstract_(AbstractHeapType::Exn, true);
const STRUCT: ValType = abstract_(AbstractHeapType::Struct, true);
const CONT: ValType = abstract_(AbstractHeapType::Struct, false);

const fn abstract_(ty: AbstractHeapType, nullable: bool) -> ValType {
    ValType::Ref(RefType { nullable, heap_type: HeapType::Abstract { shared: false, ty } })
}

#[derive(Clone)]
enum Form { Func(Vec<ValType>, Vec<ValType>), Cont(u32), Other }

/// A function that this tool adds.
#[derive(Clone, PartialEq, Eq, Hash)]
enum Helper {
    New(u32), Body(u32), Results(u32), Bind(u32, u32),
    /// The type, the tag of resume_throw or None, whether the exception is an operand, and the handlers: the tag and whether it is for a switch.
    Resume(u32, Option<u32>, bool, Vec<(u32, bool)>),
    Exn(u32), Is(u32), Payload(u32), Suspend(u32), Switch(u32, u32),
}

#[derive(Default)]
struct Lower {
    forms: Vec<Form>, types: Vec<(Vec<ValType>, Vec<ValType>)>, tags: Vec<u32>,
    imported: u32, defined: u32, globals: u32,
    /// Where the glue's own things begin, or None when several modules share it and import its functions.
    linked: Option<Linked>,
    helpers: HashMap<Helper, u32>, made: Vec<Option<(u32, Function)>>, bodies: Vec<u32>,
    local: u32,
    /// Of a function type whose last parameter is a continuation: the type of that one.
    lasts: HashMap<u32, u32>,
}

/// The glue in the module: its functions stand behind those of the module, and before those that this tool adds.
#[derive(Default, Clone)]
struct Linked { types: u32, functions: u32, first_type: u32, first: u32, first_import: u32, globals: u32, names: HashMap<String, u32> }

/// How many functions of stacks-1 the glue imports.
const STACKS: u32 = 4;

type Result<T> = std::result::Result<T, Error<std::convert::Infallible>>;
type I<'a> = Instruction<'a>;

impl Reencode for Lower {
    type Error = std::convert::Infallible;
    fn function_index(&mut self, f: u32) -> Result<u32> { Ok(if f < self.imported { f } else { f + self.more() }) }
    // The glue's table is the first, for there `new` looks a function up.
    fn table_index(&mut self, t: u32) -> Result<u32> { Ok(t + self.linked.is_some() as u32) }
    fn heap_type(&mut self, t: wasmparser::HeapType) -> Result<HeapType> {
        use wasmparser::AbstractHeapType as A;
        if let wasmparser::HeapType::Abstract { ty: A::Cont, .. } = t { return Ok(HeapType::Abstract { shared: false, ty: AbstractHeapType::Struct }); }
        if let wasmparser::HeapType::Abstract { ty: A::NoCont, .. } = t { return Ok(HeapType::Abstract { shared: false, ty: AbstractHeapType::None }); }
        if let wasmparser::HeapType::Concrete(i) = t {
            if let Some(Form::Cont(_)) = self.forms.get(i.as_module_index().unwrap() as usize) { return Ok(HeapType::Abstract { shared: false, ty: AbstractHeapType::Struct }); }
        }
        utils::heap_type(self, t)
    }
    fn composite_type(&mut self, t: wasmparser::CompositeType) -> Result<CompositeType> {
        if let CompositeInnerType::Cont(_) = t.inner {
            return Ok(CompositeType { inner: wasm_encoder::CompositeInnerType::Struct(StructType { fields: Box::new([]) }), shared: false, descriptor: None, describes: None });
        }
        utils::composite_type(self, t)
    }
    fn tag_type(&mut self, t: wasmparser::TagType) -> Result<TagType> {
        let mut r = utils::tag_type(self, t)?;
        let (p, results) = self.func(r.func_type_idx);
        if !results.is_empty() { r.func_type_idx = self.ty(p, vec![]); }
        Ok(r)
    }
}

impl Reencode for Linked {
    type Error = std::convert::Infallible;
    fn function_index(&mut self, f: u32) -> Result<u32> { Ok(if f < STACKS { self.first_import + f } else { self.first + f - STACKS }) }
    fn type_index(&mut self, t: u32) -> Result<u32> { Ok(self.first_type + t) }
    fn global_index(&mut self, g: u32) -> Result<u32> { Ok(self.globals + g) }
}

impl Lower {
    /// How many functions the module imports besides its own.
    fn more(&self) -> u32 { if self.linked.is_some() { STACKS } else { GLUE.len() as u32 } }
    fn func(&self, t: u32) -> (Vec<ValType>, Vec<ValType>) {
        match &self.forms[t as usize] { Form::Func(p, r) => (p.clone(), r.clone()), _ => panic!("type {t} is no function") }
    }
    fn cont(&self, t: u32) -> (Vec<ValType>, Vec<ValType>) { self.func(self.of(t)) }
    fn of(&self, t: u32) -> u32 { match self.forms[t as usize] { Form::Cont(f) => f, _ => panic!("type {t} is no continuation") } }
    fn tag(&self, t: u32) -> (Vec<ValType>, Vec<ValType>) { self.func(self.tags[t as usize]) }

    fn ty(&mut self, p: Vec<ValType>, r: Vec<ValType>) -> u32 {
        let one = (p, r);
        let i = self.types.iter().position(|t| *t == one).unwrap_or_else(|| { self.types.push(one); self.types.len() - 1 });
        self.forms.len() as u32 + self.linked.as_ref().map_or(0, |l| l.types) + i as u32
    }
    fn glue(&self, name: &str) -> I<'static> { I::Call(match &self.linked { Some(l) => l.first + l.names[name] - STACKS, None => self.imported + GLUE.iter().position(|g| g.0 == name).expect(name) as u32 }) }

    fn family(&self, t: ValType) -> &'static str {
        match t {
            ValType::I32 => "i32", ValType::I64 => "i64", ValType::F32 => "f32", ValType::F64 => "f64", ValType::V128 => "v128",
            ValType::Ref(r) => match r.heap_type {
                HeapType::Abstract { ty, .. } => match ty {
                    AbstractHeapType::Func | AbstractHeapType::NoFunc => "func", AbstractHeapType::Extern | AbstractHeapType::NoExtern => "extern",
                    AbstractHeapType::Exn | AbstractHeapType::NoExn => "exn", _ => "any",
                },
                HeapType::Concrete(i) => if let Form::Func(..) = self.forms[i as usize] { "func" } else { "any" },
                _ => panic!(),
            },
        }
    }
    fn put(&self, b: &mut Vec<I<'static>>, from: u32, types: &[ValType]) {
        for (i, t) in types.iter().enumerate() { b.push(I::LocalGet(from + i as u32)); b.push(self.glue(&format!("put {}", self.family(*t)))); }
    }
    fn get(&self, b: &mut Vec<I<'static>>, types: &[ValType]) {
        for t in types {
            let family = self.family(*t);
            b.push(self.glue(&format!("get {family}")));
            if let ValType::Ref(r) = t {
                if family == "any" || family == "func" { b.push(if r.nullable { I::RefCastNullable(r.heap_type) } else { I::RefCastNonNull(r.heap_type) }); }
                else if !r.nullable { b.push(I::RefAsNonNull); }
            }
        }
    }

    /// The number of a helper. It is made at the first use.
    fn helper(&mut self, h: Helper) -> I<'static> {
        if let Some(i) = self.helpers.get(&h) { return I::Call(*i); }
        let k = self.made.len();
        let index = self.imported + self.more() + self.defined + self.linked.as_ref().map_or(0, |l| l.functions) + k as u32;
        self.helpers.insert(h.clone(), index);
        self.made.push(None);
        let (mut p, mut r, mut locals, mut b) = (vec![], vec![], vec![], vec![]);
        let block = |t| I::Block(t);
        match h {
            Helper::New(ct) => {
                let ft = self.of(ct);
                p = vec![ValType::Ref(RefType { nullable: true, heap_type: HeapType::Concrete(ft) })];
                r = vec![CONT];
                let I::Call(body) = self.helper(Helper::Body(ft)) else { panic!() };
                self.bodies.push(body);
                b.extend([I::RefFunc(body), I::LocalGet(0), self.glue("new")]);
            }
            Helper::Body(ft) => {
                let (args, results) = self.func(ft);
                let at: Vec<u32> = (0..results.len() as u32).collect();
                locals = results.iter().map(|t| match t { ValType::Ref(x) => ValType::Ref(RefType { nullable: true, ..*x }), t => *t }).collect();
                let f = locals.len() as u32;
                let callee = ValType::Ref(RefType { nullable: true, heap_type: HeapType::Concrete(ft) });
                locals.push(callee);
                b.extend([self.glue("f"), I::RefCastNullable(HeapType::Concrete(ft)), I::LocalSet(f)]);
                self.get(&mut b, &args);
                b.extend([I::LocalGet(f), I::CallRef(ft)]);
                b.extend(at.iter().rev().map(|i| I::LocalSet(*i)));
                self.put(&mut b, 0, &results);
            }
            Helper::Results(ct) => { r = self.cont(ct).1; self.get(&mut b, &r); }
            Helper::Bind(from, to) => {
                let (all, left) = (self.cont(from).0, self.cont(to).0);
                p = all[..all.len() - left.len()].to_vec();
                self.put(&mut b, 0, &p);
                b.extend([I::LocalGet(p.len() as u32), self.glue("bind")]);
                p.push(STRUCT);
                r = vec![CONT];
            }
            Helper::Resume(ct, tag, thrown, handlers) => {
                r = vec![ValType::I32];
                if let Some(e) = tag { p = self.tag(e).0; } else if thrown { p = vec![EXN]; } else { p = self.cont(ct).0; self.put(&mut b, 0, &p); }
                let c = p.len() as u32;
                b.push(I::LocalGet(c));
                if let Some(e) = tag { b.extend((0..c).map(I::LocalGet)); b.push(self.helper(Helper::Exn(e))); } else if thrown { b.push(I::LocalGet(0)); }
                b.extend([self.glue(if tag.is_some() || thrown { "resume throw" } else { "resume" }), I::LocalSet(c)]);
                p.push(STRUCT);
                use wasm_encoder::BlockType::Empty;
                b.extend([I::Loop(Empty), block(Empty), block(Empty), block(Empty), block(Empty)]);
                b.extend([I::LocalGet(c), self.glue("go"), I::BrTable(vec![0, 1, 2].into(), 3), I::End]);
                b.extend([I::I32Const(0), I::Return, I::End]);
                for switch in [false, true] {
                    // First the handlers of a suspend, behind the end of an exception those of a switch.
                    if switch { b.extend([self.glue("exn"), I::ThrowRef, I::End]); }
                    for (i, (e, s)) in handlers.iter().enumerate() {
                        if *s != switch { continue; }
                        b.extend([self.helper(Helper::Is(*e)), I::If(Empty)]);
                        if switch { b.extend([self.glue("switched"), I::LocalSet(c), I::Br(1)]); } else { b.extend([I::I32Const(i as i32 + 1), I::Return]); }
                        b.push(I::End);
                    }
                    b.push(self.glue("forward"));
                    b.push(I::Br(if switch { 0 } else { 2 }));
                    if !switch { b.push(I::End); }
                }
                b.extend([I::End, I::Unreachable]);
            }
            Helper::Exn(e) => {
                p = self.tag(e).0;
                r = vec![EXN];
                use wasm_encoder::BlockType::*;
                b.extend([block(Result(EXN)), I::TryTable(Empty, vec![Catch::AllRef { label: 0 }].into())]);
                b.extend((0..p.len() as u32).map(I::LocalGet));
                b.extend([I::Throw(e), I::End, I::Unreachable, I::End]);
            }
            Helper::Is(e) | Helper::Payload(e) => {
                let is = h == Helper::Is(e);
                let values = self.tag(e).0;
                let t = self.ty(vec![], values.clone());
                use wasm_encoder::BlockType::*;
                b.extend([block(Empty), block(FunctionType(t)), I::TryTable(Empty, vec![Catch::One { tag: e, label: 0 }, Catch::All { label: 1 }].into())]);
                b.extend([self.glue("exn"), I::ThrowRef, I::End, I::Unreachable, I::End]);
                if is { b.extend(values.iter().map(|_| I::Drop)); b.extend([I::I32Const(1), I::Return, I::End, I::I32Const(0)]); r = vec![ValType::I32]; }
                else { b.extend([I::Return, I::End, I::Unreachable]); r = values; }
            }
            Helper::Suspend(e) => {
                (p, r) = self.tag(e);
                b.extend((0..p.len() as u32).map(I::LocalGet));
                b.extend([self.helper(Helper::Exn(e)), self.glue("suspend")]);
                self.get(&mut b, &r);
            }
            Helper::Switch(ct, e) => {
                // The last argument of the other one is what this one becomes.
                p = self.source(ct);
                r = self.cont(self.last(ct)).0;
                self.put(&mut b, 0, &p);
                b.extend([I::LocalGet(p.len() as u32), self.helper(Helper::Exn(e)), self.glue("switch")]);
                p.push(STRUCT);
                self.get(&mut b, &r);
            }
        }
        let mut f = Function::new_with_locals_types(locals);
        for one in &b { f.instruction(one); }
        f.instruction(&I::End);
        let t = self.ty(p, r);
        self.made[k] = Some((t, f));
        I::Call(index)
    }
    fn source(&self, ct: u32) -> Vec<ValType> { let mut p = self.cont(ct).0; p.pop(); p }
    fn last(&self, ct: u32) -> u32 { self.lasts[&self.of(ct)] }

    fn operator(&mut self, op: Operator, f: &mut Function) -> Result<()> {
        match op {
            Operator::ContNew { cont_type_index } => { let h = self.helper(Helper::New(cont_type_index)); f.instruction(&h); }
            Operator::ContBind { argument_index, result_index } => { let h = self.helper(Helper::Bind(argument_index, result_index)); f.instruction(&h); }
            Operator::Suspend { tag_index } => { let h = self.helper(Helper::Suspend(tag_index)); f.instruction(&h); }
            Operator::Switch { cont_type_index, tag_index } => { let h = self.helper(Helper::Switch(cont_type_index, tag_index)); f.instruction(&h); }
            Operator::Resume { cont_type_index, resume_table } => self.resume(cont_type_index, None, false, resume_table, f),
            Operator::ResumeThrow { cont_type_index, tag_index, resume_table } => self.resume(cont_type_index, Some(tag_index), false, resume_table, f),
            Operator::ResumeThrowRef { cont_type_index, resume_table } => self.resume(cont_type_index, None, true, resume_table, f),
            op => { let i = self.instruction(op)?; f.instruction(&i); }
        }
        Ok(())
    }

    fn resume(&mut self, ct: u32, tag: Option<u32>, thrown: bool, table: wasmparser::ResumeTable, f: &mut Function) {
        let (mut handlers, mut labels) = (vec![], vec![]);
        for one in table.handlers {
            match one {
                wasmparser::Handle::OnLabel { tag, label } => { handlers.push((tag, false)); labels.push(label); }
                wasmparser::Handle::OnSwitch { tag } => { handlers.push((tag, true)); labels.push(0); }
            }
        }
        f.instruction(&self.helper(Helper::Resume(ct, tag, thrown, handlers.clone())));
        f.instruction(&I::LocalSet(self.local));
        for (i, (e, switch)) in handlers.iter().enumerate() {
            if *switch { continue; }
            f.instruction(&I::LocalGet(self.local)).instruction(&I::I32Const(i as i32 + 1)).instruction(&I::I32Eq).instruction(&I::If(BlockType::Empty));
            f.instruction(&self.helper(Helper::Payload(*e))).instruction(&self.glue("cont")).instruction(&I::Br(labels[i] + 1)).instruction(&I::End);
        }
        f.instruction(&self.helper(Helper::Results(ct)));
    }
}

/// shared: it imports the glue, so that several modules can hand each other continuations. Otherwise the glue is in it. Gives the module, which has to be valid, and for places in it those in the old one, 0 for the glue.
pub fn calls(file: &[u8], shared: bool) -> (Vec<u8>, Vec<(u64, u64)>) { make(file, shared).unwrap_or_else(|e| crate::fail(&e.to_string())) }

/// What several modules can share.
pub fn glue() -> &'static [u8] { FILE }

fn make(file: &[u8], shared: bool) -> Result<(Vec<u8>, Vec<(u64, u64)>)> {
    let mut l = Lower::default();
    let payloads: Vec<Payload> = Parser::new(0).parse_all(file).collect::<std::result::Result<_, _>>()?;
    // The kinds of the types first, since the others are written with them.
    let mut functions = vec![];
    for one in &payloads {
        match one {
            Payload::TypeSection(s) => {
                let all: Vec<_> = s.clone().into_iter().collect::<std::result::Result<Vec<_>, _>>()?.into_iter().flat_map(|g| g.into_types()).collect();
                for t in &all {
                    l.forms.push(match &t.composite_type.inner {
                        CompositeInnerType::Func(_) => Form::Func(vec![], vec![]),
                        CompositeInnerType::Cont(c) => Form::Cont(c.0.as_module_index().unwrap()),
                        _ => Form::Other,
                    });
                }
                for (i, t) in all.iter().enumerate() {
                    if let CompositeInnerType::Func(f) = &t.composite_type.inner {
                        if let Some(wasmparser::ValType::Ref(r)) = f.params().last() {
                            if let wasmparser::HeapType::Concrete(c) = r.heap_type() { l.lasts.insert(i as u32, c.as_module_index().unwrap()); }
                        }
                        let f = utils::func_type(&mut l, f.clone())?;
                        l.forms[i] = Form::Func(f.params().to_vec(), f.results().to_vec());
                    }
                }
            }
            Payload::ImportSection(s) => for i in s.clone().into_imports() {
                match i?.ty {
                    TypeRef::Func(_) => l.imported += 1, TypeRef::Tag(t) => l.tags.push(t.func_type_idx), TypeRef::Global(_) => l.globals += 1,
                    TypeRef::Table(_) if !shared => crate::fail("stack switching in a module that imports a table is not known here"),
                    _ => {}
                }
            },
            Payload::GlobalSection(s) => l.globals += s.count(),
            Payload::FunctionSection(s) => for t in s.clone() { functions.push(t?); l.defined += 1; },
            Payload::TagSection(s) => for t in s.clone() { l.tags.push(t?.func_type_idx); },
            _ => {}
        }
    }
    let mut glue: Vec<Payload> = vec![];
    if !shared {
        glue = Parser::new(0).parse_all(FILE).collect::<std::result::Result<_, _>>()?;
        let mut one = Linked { first_type: l.forms.len() as u32, first_import: l.imported, first: l.imported + STACKS + l.defined, globals: l.globals, ..Default::default() };
        for p in &glue {
            match p {
                Payload::TypeSection(s) => one.types = s.clone().into_iter().map(|g| g.unwrap().into_types().count() as u32).sum(),
                Payload::FunctionSection(s) => one.functions = s.count(),
                Payload::ExportSection(s) => for e in s.clone() { let e = e?; one.names.insert(e.name.to_string(), e.index); },
                _ => {}
            }
        }
        l.linked = Some(one);
    }
    let (mut imports, mut tables, mut memories, mut tags, mut globals) = (ImportSection::new(), TableSection::new(), MemorySection::new(), TagSection::new(), GlobalSection::new());
    let (mut exports, mut elements, mut code, mut data) = (ExportSection::new(), ElementSection::new(), CodeSection::new(), DataSection::new());
    let (mut start, mut count, mut at) = (None, None, 0);
    // For each function: how far its new instructions are from its start, and where the old ones stand.
    let mut starts: Vec<Vec<(u32, u64)>> = vec![];
    let (mut names, mut notes) = (None, vec![]);
    if let Some(one) = &mut l.linked { for p in &glue { if let Payload::TableSection(s) = p { one.parse_table_section(&mut tables, s.clone())? } } }
    for one in Parser::new(0).parse_all(file) {
        match one? {
            Payload::ImportSection(s) => l.parse_import_section(&mut imports, s)?,
            Payload::TableSection(s) => l.parse_table_section(&mut tables, s)?,
            Payload::MemorySection(s) => l.parse_memory_section(&mut memories, s)?,
            Payload::TagSection(s) => l.parse_tag_section(&mut tags, s)?,
            Payload::GlobalSection(s) => l.parse_global_section(&mut globals, s)?,
            Payload::ExportSection(s) => l.parse_export_section(&mut exports, s)?,
            Payload::StartSection { func, .. } => start = Some(l.function_index(func)?),
            Payload::ElementSection(s) => l.parse_element_section(&mut elements, s)?,
            Payload::DataCountSection { count: n, .. } => count = Some(n),
            Payload::DataSection(s) => l.parse_data_section(&mut data, s)?,
            Payload::CodeSectionEntry(body) => {
                let mut locals = vec![];
                l.local = l.func(functions[at]).0.len() as u32;
                at += 1;
                for one in body.get_locals_reader()? { let (n, t) = one?; l.local += n; locals.push((n, l.val_type(t)?)); }
                locals.push((1, ValType::I32));
                let mut f = Function::new(locals);
                let mut places = vec![];
                for op in body.get_operators_reader()?.into_iter_with_offsets() { let (op, old) = op?; places.push((f.byte_len() as u32, old as u64)); l.operator(op, &mut f)?; }
                starts.push(places);
                code.function(&f);
            }
            Payload::CustomSection(c) => match c.as_known() {
                // Names may be damaged, and then there are none.
                KnownCustom::Name(r) => for n in r { if let Ok(wasmparser::Name::Function(n)) = n {
                    let (mut map, mut s) = (NameMap::new(), NameSection::new());
                    for one in n.into_iter().filter_map(|n| n.ok()) { map.append(l.function_index(one.index)?, one.name) }
                    s.functions(&map);
                    names = Some(s);
                } },
                _ => notes.push(c),
            },
            _ => {}
        }
    }
    let mut list = FunctionSection::new();
    for t in functions { list.function(t); }
    if let Some(one) = &mut l.linked { for p in &glue { match p {
        Payload::ImportSection(s) => one.parse_import_section(&mut imports, s.clone())?,
        Payload::FunctionSection(s) => one.parse_function_section(&mut list, s.clone())?,
        Payload::GlobalSection(s) => one.parse_global_section(&mut globals, s.clone())?,
        Payload::ElementSection(s) => one.parse_element_section(&mut elements, s.clone())?,
        Payload::CodeSectionEntry(b) => one.parse_function_body(&mut code, b.clone())?,
        _ => {}
    } } }
    else { for (name, p, r) in GLUE { let t = l.ty(p.to_vec(), r.to_vec()); imports.import("glue", name, EntityType::Function(t)); } }
    for one in &l.made { let (t, f) = one.as_ref().unwrap(); list.function(*t); code.function(f); }
    if !l.bodies.is_empty() { elements.declared(Elements::Functions(l.bodies.clone().into())); }
    let mut types = TypeSection::new();
    for one in &payloads { if let Payload::TypeSection(s) = one { l.parse_type_section(&mut types, s.clone())?; } }
    if let Some(one) = &mut l.linked { for p in &glue { if let Payload::TypeSection(s) = p { one.parse_type_section(&mut types, s.clone())? } } }
    for (p, r) in l.types.clone() { types.ty().function(p, r); }

    let mut m = Module::new();
    m.section(&types).section(&imports).section(&list).section(&tables).section(&memories).section(&tags).section(&globals).section(&exports);
    if let Some(f) = start { m.section(&StartSection { function_index: f }); }
    m.section(&elements);
    if let Some(n) = count { m.section(&DataCountSection { count: n }); }
    m.section(&code).section(&data);
    if let Some(s) = names { m.section(&s); }
    for c in notes { m.section(&CustomSection { name: c.name().into(), data: c.data().into() }); }
    let wasm = m.finish();
    let mut places = vec![];
    let mut starts = starts.into_iter();
    for p in Parser::new(0).parse_all(&wasm) { if let Payload::CodeSectionEntry(b) = p? { for (at, old) in starts.next().unwrap_or(vec![(0, 0)]) { places.push((b.range().start as u64 + at as u64, old)) } } }
    Ok((wasm, places))
}
