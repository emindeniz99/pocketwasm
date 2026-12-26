//! join-component [-cs FILE.cs] PROGRAM.wasm [PLUGIN.wasm...] OUT.wasm: makes one ordinary module of a component without async and the plugins that it needs, such as plugins/components for WASI 0.2, for a game without a loader for components. -cs: also the C# between the game and the module. README.md has the rest.
//!
//! wasmtime's library takes the component apart into core modules and writes the glue between their memories. This joins them: one list of functions, one table after the other, and one memory. The memory of the program starts at 0, so the game sees its places as they are. Those of the plugins stand behind it and move when it grows.
mod csharp;
use std::collections::HashMap;
use wasm_encoder::reencode::{Error, Reencode};
use wasm_encoder::{BlockType, CodeSection, ConstExpr, DataSection, ElementSection, EntityType, ExportKind, ExportSection, Function, FunctionSection, GlobalSection, GlobalType, ImportSection, Instruction as I, MemorySection, MemoryType, Module, StartSection, TableSection, TypeSection, ValType};
use wasmparser::{ExternalKind, FuncType, MemArgTarget, Operator as O, Parser, Payload, TypeRef};
use wasmtime_environ::component::{CanonicalOptionsDataModel, Component, ComponentTypes, ComponentTypesBuilder, CoreDef, CoreExport, Export, ExportItem, GlobalInitializer, InstantiateModule, InterfaceType, Trampoline, Translator, TypeDef, Transcode, FixedEncoding, TypeResourceTable, UnsafeIntrinsic};
use wasmtime_environ::{EntityIndex, EntityRef, ScopeVec, Tunables};

/// A core module of the component, once for each instance, and where its parts are in the joined one.
struct Part<'a> {
    wasm: &'a [u8],
    arguments: Vec<Target>,
    types: Vec<FuncType>,
    signatures: Vec<u32>, // of each function, also the imported ones
    imports: Vec<TypeRef>,
    exports: HashMap<&'a str, (ExternalKind, u32)>,
    start: Option<u32>,
    data: u32,
    elements: u32,
    own_memories: Vec<(u64, Option<u64>)>,
    own: [u32; 4], // functions, tables, memories, globals that it does not import
    type_base: u32,
    data_base: u32,
    element_base: u32,
    map: [Vec<u32>; 4],
}

#[derive(Clone)]
enum Target {
    Of(usize, EntityIndex),
    Named(usize, String),
    Flags(usize),
    Helper(usize),
    /// The number that a call keeps for itself: 0 reads the first, 1 writes it, 2 and 3 the second.
    Context(u32),
}

struct Region { min: u64, max: Option<u64>, base: u32, size: u32, grow: u32, start: u64 } // base, size: globals

fn fail(text: &str) -> ! { eprintln!("join-component: {text}"); std::process::exit(1) }

fn kind(k: ExternalKind) -> usize {
    match k { ExternalKind::Func => 0, ExternalKind::Table => 1, ExternalKind::Memory => 2, ExternalKind::Global => 3, _ => fail("tags are not known here") }
}

fn read<'a>(wasm: &'a [u8], arguments: Vec<Target>) -> Part<'a> {
    let mut p = Part { wasm, arguments, types: vec![], signatures: vec![], imports: vec![], exports: HashMap::new(), start: None, data: 0, elements: 0, own_memories: vec![], own: [0; 4], type_base: 0, data_base: 0, element_base: 0, map: Default::default() };
    for payload in Parser::new(0).parse_all(wasm) {
        match payload.unwrap() {
            Payload::TypeSection(r) => for t in r.into_iter_err_on_gc_types() { p.types.push(t.unwrap()) },
            Payload::ImportSection(r) => for i in r.into_imports() {
                let i = i.unwrap();
                if let TypeRef::Func(t) = i.ty { p.signatures.push(t) }
                p.imports.push(i.ty);
            },
            Payload::FunctionSection(r) => for t in r { p.signatures.push(t.unwrap()); p.own[0] += 1 },
            Payload::TableSection(r) => p.own[1] = r.count(),
            Payload::MemorySection(r) => for m in r { let m = m.unwrap(); p.own_memories.push((m.initial, m.maximum)); p.own[2] += 1 },
            Payload::GlobalSection(r) => p.own[3] = r.count(),
            Payload::ExportSection(r) => for e in r { let e = e.unwrap(); p.exports.insert(e.name, (e.kind, e.index)); },
            Payload::StartSection { func, .. } => p.start = Some(func),
            Payload::DataSection(r) => p.data = r.count(),
            Payload::ElementSection(r) => p.elements = r.count(),
            Payload::TagSection(_) => fail("a module with exceptions"),
            _ => {}
        }
    }
    p
}

struct Joiner<'a> { parts: Vec<Part<'a>>, flags: u32, context: u32, helpers: Vec<u32>, regions: Vec<Region> }

impl Joiner<'_> {
    fn find(&self, t: &Target) -> u32 {
        match t {
            Target::Of(part, EntityIndex::Function(i)) => self.parts[*part].map[0][i.index()],
            Target::Of(part, EntityIndex::Table(i)) => self.parts[*part].map[1][i.index()],
            Target::Of(part, EntityIndex::Memory(i)) => self.parts[*part].map[2][i.index()],
            Target::Of(part, EntityIndex::Global(i)) => self.parts[*part].map[3][i.index()],
            Target::Of(..) => fail("a tag crosses"),
            Target::Named(part, name) => { let (k, i) = self.parts[*part].exports[name.as_str()]; self.parts[*part].map[kind(k)][i as usize] }
            Target::Flags(i) => self.flags + *i as u32,
            Target::Helper(i) => self.helpers[*i],
            Target::Context(i) => self.context + i,
        }
    }
}

/// The numbers of one part in the joined module.
struct Numbers<'a>(&'a Part<'a>);
impl Reencode for Numbers<'_> {
    type Error = std::convert::Infallible;
    fn type_index(&mut self, i: u32) -> Result<u32, Error<Self::Error>> { Ok(self.0.type_base + i) }
    fn function_index(&mut self, i: u32) -> Result<u32, Error<Self::Error>> { Ok(self.0.map[0][i as usize]) }
    fn table_index(&mut self, i: u32) -> Result<u32, Error<Self::Error>> { Ok(self.0.map[1][i as usize]) }
    fn memory_index(&mut self, _: u32) -> Result<u32, Error<Self::Error>> { Ok(0) }
    fn global_index(&mut self, i: u32) -> Result<u32, Error<Self::Error>> { Ok(self.0.map[3][i as usize]) }
    fn data_index(&mut self, i: u32) -> Result<u32, Error<Self::Error>> { Ok(self.0.data_base + i) }
    fn element_index(&mut self, i: u32) -> Result<u32, Error<Self::Error>> { Ok(self.0.element_base + i) }
}

fn memory(a: &wasmparser::MemArg) -> u32 { match a.target { MemArgTarget::Memory(m) => m, _ => fail("a new kind of load or store") } }

/// The memory that a load or store goes to, and what it stores.
fn access(op: &O) -> Option<(u32, Option<ValType>)> {
    Some(match op {
        O::I32Load { memarg } | O::I64Load { memarg } | O::F32Load { memarg } | O::F64Load { memarg } | O::I32Load8S { memarg } | O::I32Load8U { memarg } | O::I32Load16S { memarg } | O::I32Load16U { memarg }
        | O::I64Load8S { memarg } | O::I64Load8U { memarg } | O::I64Load16S { memarg } | O::I64Load16U { memarg } | O::I64Load32S { memarg } | O::I64Load32U { memarg } => (memory(memarg), None),
        O::I32Store { memarg } | O::I32Store8 { memarg } | O::I32Store16 { memarg } => (memory(memarg), Some(ValType::I32)),
        O::I64Store { memarg } | O::I64Store8 { memarg } | O::I64Store16 { memarg } | O::I64Store32 { memarg } => (memory(memarg), Some(ValType::I64)),
        O::F32Store { memarg } => (memory(memarg), Some(ValType::F32)),
        O::F64Store { memarg } => (memory(memarg), Some(ValType::F64)),
        _ => return None,
    })
}

/// Code of a part whose memory is not the first one, or that changes the size of one: each place moves to where its memory stands now.
fn body(part: &Part, regions: &[Region], index: usize, code: wasmparser::FunctionBody) -> Function {
    let mut numbers = Numbers(part);
    let mut locals = vec![];
    let mut next = part.types[part.signatures[index] as usize].params().len() as u32;
    for l in code.get_locals_reader().unwrap() { let (n, t) = l.unwrap(); locals.push((n, numbers.val_type(t).unwrap())); next += n; }
    let moves = regions.len() > 1 && part.map[2].iter().any(|&m| m > 0);
    let scratch = |t: ValType| next + match t { ValType::I32 => 0, ValType::I64 => 2, ValType::F32 => 3, _ => 4 };
    if moves { locals.extend([(2, ValType::I32), (1, ValType::I64), (1, ValType::F32), (1, ValType::F64)]) }
    let mut f = Function::new(locals);
    let to = |f: &mut Function, m: u32| { let m = part.map[2][m as usize] as usize; if m > 0 { f.instruction(&I::GlobalGet(regions[m].base)); f.instruction(&I::I32Add); } };
    for op in code.get_operators_reader().unwrap() {
        let op = op.unwrap();
        // The glue catches what the other side throws. No part has a tag, so nobody throws.
        if let O::TryTable { try_table } = &op { f.instruction(&I::Block(numbers.block_type(try_table.ty).unwrap())); continue }
        if regions.len() > 1 {
            match op {
                O::MemorySize { mem } => { f.instruction(&I::GlobalGet(regions[part.map[2][mem as usize] as usize].size)); continue }
                O::MemoryGrow { mem } => { f.instruction(&I::Call(regions[part.map[2][mem as usize] as usize].grow)); continue }
                _ => {}
            }
        }
        if moves {
            match &op {
                O::MemoryCopy { dst_mem, src_mem } => {
                    f.instruction(&I::LocalSet(next));
                    to(&mut f, *src_mem);
                    f.instruction(&I::LocalSet(next + 1));
                    to(&mut f, *dst_mem);
                    f.instruction(&I::LocalGet(next + 1)); f.instruction(&I::LocalGet(next));
                }
                O::MemoryFill { mem } | O::MemoryInit { mem, .. } => {
                    f.instruction(&I::LocalSet(next)); f.instruction(&I::LocalSet(next + 1));
                    to(&mut f, *mem);
                    f.instruction(&I::LocalGet(next + 1)); f.instruction(&I::LocalGet(next));
                }
                _ => match access(&op) {
                    Some((m, None)) => to(&mut f, m),
                    Some((m, Some(t))) if part.map[2][m as usize] > 0 => {
                        f.instruction(&I::LocalSet(scratch(t)));
                        to(&mut f, m);
                        f.instruction(&I::LocalGet(scratch(t)));
                    }
                    Some(_) => {}
                    None if format!("{op:?}").contains("memarg") => fail("a plugin with SIMD or atomics"),
                    None => {}
                },
            }
        }
        f.instruction(&numbers.instruction(op).unwrap());
    }
    f
}

/// Which registers of a call to the game are places: lists and texts, and where a result goes that does not fit.
fn places(types: &ComponentTypes, name: &str, f: &wasmtime_environ::component::TypeFunc, first: bool) -> Vec<usize> {
    let (mut r, mut at) = (vec![], 0);
    let count = |t: &InterfaceType| types.canonical_abi(t).flat_count(17).unwrap_or(17);
    for t in types[f.params].types.iter() {
        match t {
            InterfaceType::String => r.push(at),
            InterfaceType::List(l) => { if !first && !matches!(types[*l].element, InterfaceType::U8 | InterfaceType::S8) { fail(&format!("{name}: a plugin gives the game more than bytes")) } r.push(at) }
            InterfaceType::Bool | InterfaceType::U8 | InterfaceType::S8 | InterfaceType::U16 | InterfaceType::S16 | InterfaceType::U32 | InterfaceType::S32 | InterfaceType::U64 | InterfaceType::S64 | InterfaceType::Float32 | InterfaceType::Float64 | InterfaceType::Char | InterfaceType::Enum(_) | InterfaceType::Flags(_) => {}
            _ if first => {}
            _ => fail(&format!("{name}: a plugin gives the game a type with parts")),
        }
        at += count(t);
    }
    if at > 16 && !first { fail(&format!("{name}: too many parameters")) }
    if types[f.results].types.iter().map(count).sum::<usize>() > 1 { r.push(at) }
    // Our own interface writes this place as a number.
    if name == "app:services/raw#info" { r.push(3) }
    r
}

/// The program with the plugins that give what it needs, as one component.
fn compose(files: &[String]) -> Vec<u8> {
    let bytes = |f: &String| std::fs::read(f).unwrap_or_else(|e| fail(&format!("{f}: {e}")));
    if files.len() == 1 { return bytes(&files[0]) }
    let mut graph = wac_graph::CompositionGraph::new();
    let mut all = files.iter().enumerate().map(|(i, f)| {
        let one = wac_graph::types::Package::from_bytes(&format!("part:p{i}"), None, bytes(f), graph.types_mut()).unwrap_or_else(|e| fail(&format!("{f}: {e:#}")));
        graph.register_package(one).unwrap()
    }).collect::<Vec<_>>();
    let program = all.remove(0);
    // A program that needs nothing of the plugins stays as it is.
    match wac_graph::plug(&mut graph, all, program) { Ok(()) => {} Err(wac_graph::PlugError::NoPlugHappened) => return bytes(&files[0]), Err(e) => fail(&format!("{e:?}")) }
    graph.encode(Default::default()).unwrap_or_else(|e| fail(&format!("{e:?}")))
}

fn main() {
    let mut a: Vec<String> = std::env::args().skip(1).collect();
    let cs = if a.first().is_some_and(|x| x == "-cs") && a.len() > 2 { a.remove(0); Some(a.remove(0)) } else { None };
    if a.len() < 2 { fail("[-cs FILE.cs] PROGRAM.wasm [PLUGIN.wasm...] OUT.wasm") }
    let to = a.pop().unwrap();
    let file = compose(&a);
    let runtime = wat::parse_str(include_str!("runtime.wat")).unwrap();
    let tunables = Tunables::default_u32();
    let mut validator = wasmparser::Validator::new_with_features(wasmparser::WasmFeatures::all());
    let mut builder = ComponentTypesBuilder::new(&validator);
    let glue = ScopeVec::new();
    let (made, modules) = Translator::new(&tunables, &mut validator, &mut builder, &glue).translate(&file).unwrap_or_else(|e| fail(&format!("{e:?}")));
    let component: &Component = &made.component;
    let resource_tables = builder.num_resource_tables();
    let types = builder.finish(component).0;

    // ---- what there is
    let target = |d: &CoreDef| match d {
        CoreDef::Export(CoreExport { instance, item: ExportItem::Index(i) }) => Target::Of(instance.index(), *i),
        CoreDef::Export(CoreExport { instance, item: ExportItem::Name(n) }) => Target::Named(instance.index(), n.to_string()),
        CoreDef::InstanceFlags(i) => Target::Flags(i.index()),
        CoreDef::Trampoline(i) => Target::Helper(i.index()),
        CoreDef::UnsafeIntrinsic(UnsafeIntrinsic::ContextGetI32_0) => Target::Context(0),
        CoreDef::UnsafeIntrinsic(UnsafeIntrinsic::ContextSetI32_0) => Target::Context(1),
        CoreDef::UnsafeIntrinsic(UnsafeIntrinsic::ContextGetI32_1) => Target::Context(2),
        CoreDef::UnsafeIntrinsic(UnsafeIntrinsic::ContextSetI32_1) => Target::Context(3),
        CoreDef::UnsafeIntrinsic(i) => fail(&format!("an intrinsic of wasmtime: {i:?}")),
    };
    let mut parts: Vec<Part> = vec![];
    let (mut memories, mut reallocs, mut posts, mut destroy, mut lowered) = (HashMap::new(), HashMap::new(), HashMap::new(), HashMap::new(), HashMap::new());
    for one in component.initializers.iter() {
        match one {
            GlobalInitializer::InstantiateModule(InstantiateModule::Static(i, arguments), _) => parts.push(read(modules[*i].wasm, arguments.iter().map(target).collect())),
            GlobalInitializer::InstantiateModule(..) => fail("a module that is imported"),
            GlobalInitializer::LowerImport { index, import } => { lowered.insert(index.index(), *import); }
            GlobalInitializer::ExtractMemory(m) => { memories.insert(m.index.index(), match &m.export.item { ExportItem::Index(i) => Target::Of(m.export.instance.index(), EntityIndex::Memory(*i)), ExportItem::Name(n) => Target::Named(m.export.instance.index(), n.to_string()) }); }
            GlobalInitializer::ExtractRealloc(r) => { reallocs.insert(r.index.index(), target(&r.def)); }
            GlobalInitializer::ExtractPostReturn(r) => { posts.insert(r.index.index(), target(&r.def)); }
            GlobalInitializer::Resource(r) => { destroy.insert(r.index.index(), (r.instance, r.dtor.as_ref().map(target))); }
            GlobalInitializer::ExtractCallback(_) | GlobalInitializer::ExtractTable(_) => fail("async"),
        }
    }
    let handles = parts.len();
    parts.push(read(&runtime, vec![]));

    // The type of each helper is the one that its first user wants.
    let mut wanted: Vec<Option<FuncType>> = vec![None; made.trampolines.len()];
    for p in &parts { for (i, t) in p.imports.iter().enumerate() { if let (TypeRef::Func(t), Target::Helper(h)) = (t, &p.arguments[i]) { wanted[*h].get_or_insert_with(|| p.types[*t as usize].clone()); } } }

    // ---- which memory is the first one: that of the exports
    let memory_of = |o: wasmtime_environ::component::OptionsIndex| match component.options[o].data_model { CanonicalOptionsDataModel::LinearMemory(m) => m, _ => fail("objects of garbage collection") };
    let (mut lifted, mut gives, mut names) = (vec![], vec![], HashMap::new());
    for (_, (_, one)) in component.import_types.iter() {
        if let TypeDef::ComponentInstance(i) = one.ty { for (name, one) in types[i].exports.iter() { if let TypeDef::Interface(t) = one.ty { names.entry(t).or_insert(name.to_string()); } } }
    }
    for (name, (index, _)) in component.exports.raw_iter() {
        match &component.export_items[*index] {
            Export::LiftedFunction { ty, func, options } => { lifted.push((name.to_string(), target(func), *options)); gives.push(csharp::Outside { interface: String::new(), name: name.to_string(), ty: *ty, letters: String::new(), done: component.options[*options].post_return.is_some() }) }
            Export::Instance { exports, .. } => for (inner, (index, _)) in exports.raw_iter() {
                match &component.export_items[*index] {
                    Export::LiftedFunction { ty, func, options } => { lifted.push((format!("{name}#{inner}"), target(func), *options)); gives.push(csharp::Outside { interface: name.to_string(), name: inner.to_string(), ty: *ty, letters: String::new(), done: component.options[*options].post_return.is_some() }) }
                    Export::Type(TypeDef::Interface(t)) => { names.entry(*t).or_insert(inner.to_string()); }
                    _ => {}
                }
            },
            _ => {}
        }
    }
    let first = lifted.iter().find_map(|(_, _, o)| memory_of(*o).memory).map(|m| memories[&m.index()].clone());

    // ---- numbers
    let mut j = Joiner { parts, flags: 0, context: 0, helpers: vec![0; made.trampolines.len()], regions: vec![] };
    // Functions of the game come first, for imports do.
    let mut imports = vec![];
    for (i, t) in made.trampolines.iter() { if let (Trampoline::LowerImport { index, lower_ty, options }, Some(ty)) = (t, &wanted[i.index()]) { imports.push((i.index(), lowered[&index.index()], *lower_ty, *options, ty.clone())) } }
    let helpers: Vec<usize> = (0..wanted.len()).filter(|&i| wanted[i].is_some()).collect();
    let memory_count: u32 = j.parts.iter().map(|p| p.own[2]).sum();
    let mut next = [imports.len() as u32 + helpers.len() as u32 + memory_count + 6 + lifted.len() as u32, 0, 0, 0]; // the growers, what passes a loan, the start, the context, and what the game calls
    for (n, h) in helpers.iter().enumerate() { j.helpers[*h] = (imports.len() + n) as u32 }
    let growers = (imports.len() + helpers.len()) as u32;
    let (loan, start) = (growers + memory_count, growers + memory_count + 1);
    j.context = start + 1;
    let outside = start + 5;
    j.flags = memory_count * 2;
    let kept = j.flags + component.num_runtime_component_instances; // the globals of the context
    next[3] = kept + 2;
    let (mut type_base, mut data_base, mut element_base) = (0, 0, 0);
    for k in 0..j.parts.len() {
        let mut map: [Vec<u32>; 4] = Default::default();
        for (i, t) in j.parts[k].imports.iter().enumerate() {
            let which = match t { TypeRef::Func(_) => 0, TypeRef::Table(_) => 1, TypeRef::Memory(_) => 2, TypeRef::Global(_) => 3, _ => fail("a tag") };
            map[which].push(j.find(&j.parts[k].arguments[i]));
        }
        for which in 0..4 { for _ in 0..j.parts[k].own[which] { map[which].push(next[which]); next[which] += 1 } }
        let p = &mut j.parts[k];
        p.map = map; p.type_base = type_base; p.data_base = data_base; p.element_base = element_base;
        type_base += p.types.len() as u32; data_base += p.data; element_base += p.elements;
    }
    // The memories in the order in which they stand: the first one changes places with whoever has 0.
    let main = first.as_ref().map_or(0, |t| j.find(t));
    for p in &mut j.parts { for m in &mut p.map[2] { if *m == main { *m = 0 } else if *m < main { *m += 1 } } }
    let mut sizes = vec![(0, None); memory_count as usize];
    for p in &j.parts { let imported = p.map[2].len() - p.own_memories.len(); for (i, m) in p.own_memories.iter().enumerate() { sizes[p.map[2][imported + i] as usize] = *m } }
    let mut at = 0;
    for (i, (min, max)) in sizes.iter().enumerate() { j.regions.push(Region { min: *min, max: *max, base: i as u32 * 2, size: i as u32 * 2 + 1, grow: growers + i as u32, start: at }); at += min << 16 }

    // ---- the module
    let (mut type_section, mut import_section, mut functions, mut tables, mut globals, mut exports, mut elements, mut code, mut data) = (TypeSection::new(), ImportSection::new(), FunctionSection::new(), TableSection::new(), GlobalSection::new(), ExportSection::new(), ElementSection::new(), CodeSection::new(), DataSection::new());
    for p in &j.parts { for t in &p.types { type_section.ty().func_type(&Numbers(p).func_type(t.clone()).unwrap()); } }
    let mut more = type_base;
    let mut ty = |s: &mut TypeSection, f: &FuncType| { s.ty().func_type(&Numbers(&j.parts[0]).func_type(f.clone()).unwrap()); more += 1; more - 1 };
    let i32s = |takes: usize, gives: usize| FuncType::new(vec![wasmparser::ValType::I32; takes], vec![wasmparser::ValType::I32; gives]);
    let runtime = |name: &str| j.find(&Target::Named(handles, name.to_string()));
    let mut seen = vec![];
    for (_, import, _, _, t) in &imports {
        let (outer, path) = &component.imports[*import];
        let interface = component.import_types[*outer].0.to_string();
        // The game gives the functions of Services under this name.
        let module = if interface == "app:services/raw" { "app".to_string() } else if path.is_empty() { String::new() } else { interface.clone() };
        let name = path.last().map_or(interface.clone(), |p| p.to_string());
        let interface = if path.is_empty() { String::new() } else { interface };
        import_section.import(&module, &name, EntityType::Function(ty(&mut type_section, t)));
        seen.push(format!("{interface}#{name}"));
    }
    let owner = |table: usize| match types[wasmtime_environ::component::TypeResourceTableIndex::new(table)] { TypeResourceTable::Concrete { ty, instance } => component.defined_resource_index(ty).map(|d| (d.index(), destroy[&d.index()].0 == instance)), _ => None };
    let mut tables_of_owners = vec![];
    for h in &helpers {
        let t = wanted[*h].as_ref().unwrap();
        functions.function(ty(&mut type_section, t));
        let takes = t.params().len() as u32;
        let mut f = Function::new([(1, ValType::I64)]);
        let all = |f: &mut Function| for i in 0..takes { f.instruction(&I::LocalGet(i)); };
        let base = |f: &mut Function, m: &wasmtime_environ::component::RuntimeMemoryIndex| { let m = j.find(&memories[&m.index()]); if m > 0 { f.instruction(&I::GlobalGet(j.regions[m as usize].base)); f.instruction(&I::I32Add); } };
        match &made.trampolines[wasmtime_environ::component::TrampolineIndex::new(*h)] {
            Trampoline::LowerImport { lower_ty, options, .. } => {
                let n = imports.iter().position(|i| i.0 == *h).unwrap();
                let memory = memory_of(*options).memory;
                let isfirst = memory.is_none_or(|m| j.find(&memories[&m.index()]) == 0);
                let places = places(&types, &seen[n], &types[*lower_ty], isfirst);
                for i in 0..takes { f.instruction(&I::LocalGet(i)); if !isfirst && places.contains(&(i as usize)) { base(&mut f, &memory.unwrap()) } }
                f.instruction(&I::Call(n as u32));
            }
            Trampoline::Transcoder { op: Transcode::Copy(e), from, to, .. } => {
                f.instruction(&I::LocalGet(2)); base(&mut f, to);
                f.instruction(&I::LocalGet(0)); base(&mut f, from);
                f.instruction(&I::LocalGet(1));
                if matches!(e, FixedEncoding::Utf16) { f.instruction(&I::I32Const(1)); f.instruction(&I::I32Shl); }
                f.instruction(&I::MemoryCopy { src_mem: 0, dst_mem: 0 });
            }
            Trampoline::ResourceNew { ty, .. } => { f.instruction(&I::I32Const(ty.index() as i32)); f.instruction(&I::LocalGet(0)); f.instruction(&I::I32Const(1)); f.instruction(&I::Call(runtime("give"))); }
            Trampoline::ResourceRep { ty, .. } | Trampoline::ResourceTransferBorrowToOwner { ty } => { f.instruction(&I::I32Const(ty.index() as i32)); f.instruction(&I::LocalGet(0)); f.instruction(&I::Call(runtime("thing"))); }
            Trampoline::ResourceDrop { ty, .. } => {
                f.instruction(&I::I32Const(ty.index() as i32)); f.instruction(&I::LocalGet(0)); f.instruction(&I::Call(runtime("drop"))); f.instruction(&I::LocalSet(takes));
                match owner(ty.index()) {
                    None => fail("a resource of the game"),
                    Some((d, _)) => if let Some(end) = &destroy[&d].1 {
                        f.instruction(&I::LocalGet(takes)); f.instruction(&I::I64Const(32)); f.instruction(&I::I64ShrU); f.instruction(&I::I32WrapI64);
                        f.instruction(&I::If(BlockType::Empty)); f.instruction(&I::LocalGet(takes)); f.instruction(&I::I32WrapI64); f.instruction(&I::Call(j.find(end))); f.instruction(&I::End);
                    },
                }
            }
            Trampoline::ResourceTransferOwn => { all(&mut f); f.instruction(&I::Call(runtime("pass"))); }
            Trampoline::ResourceTransferBorrow => { all(&mut f); f.instruction(&I::Call(loan)); }
            // A call from one component to another has a context of its own.
            Trampoline::EnterSyncCall => for one in [I::GlobalGet(kept), I::GlobalGet(kept + 1), I::Call(runtime("enter")), I::I32Const(0), I::GlobalSet(kept), I::I32Const(0), I::GlobalSet(kept + 1)] { f.instruction(&one); },
            Trampoline::ExitSyncCall => for one in [I::Call(runtime("leave")), I::LocalTee(takes), I::I32WrapI64, I::GlobalSet(kept), I::LocalGet(takes), I::I64Const(32), I::I64ShrU, I::I32WrapI64, I::GlobalSet(kept + 1)] { f.instruction(&one); },
            // wasmtime counts copies with it. The engine counts the instructions of the copy itself.
            Trampoline::HostcallFuel => { f.instruction(&I::I64Const(i64::MAX)); }
            Trampoline::Trap(_) => { f.instruction(&I::Unreachable); }
            other => fail(&format!("not known here: {other:?}")),
        }
        f.instruction(&I::End);
        code.function(&f);
    }
    for i in 0..resource_tables { if let Some((_, true)) = owner(i) { tables_of_owners.push(i) } }
    // memory.grow of one: what stands behind it moves.
    for (i, r) in j.regions.iter().enumerate() {
        functions.function(ty(&mut type_section, &i32s(1, 1)));
        let mut f = Function::new([(2, ValType::I32)]); // 1: its end, 2: the bytes behind it
        let many = r.max.unwrap_or(65536).min(65536) as i32;
        for one in [I::GlobalGet(r.size), I::LocalGet(0), I::I32Add, I::I32Const(many), I::I32GtU, I::LocalGet(0), I::I32Const(65535), I::I32GtU, I::I32Or, I::If(BlockType::Empty), I::I32Const(-1), I::Return, I::End,
            I::GlobalGet(r.base), I::GlobalGet(r.size), I::I32Const(16), I::I32Shl, I::I32Add, I::LocalSet(1), I::MemorySize(0), I::I32Const(16), I::I32Shl, I::LocalGet(1), I::I32Sub, I::LocalSet(2),
            I::LocalGet(0), I::MemoryGrow(0), I::I32Const(-1), I::I32Eq, I::If(BlockType::Empty), I::I32Const(-1), I::Return, I::End,
            I::LocalGet(1), I::LocalGet(0), I::I32Const(16), I::I32Shl, I::I32Add, I::LocalGet(1), I::LocalGet(2), I::MemoryCopy { src_mem: 0, dst_mem: 0 },
            I::LocalGet(1), I::I32Const(0), I::LocalGet(0), I::I32Const(16), I::I32Shl, I::MemoryFill(0)] { f.instruction(&one); }
        for behind in &j.regions[i + 1..] { for one in [I::GlobalGet(behind.base), I::LocalGet(0), I::I32Const(16), I::I32Shl, I::I32Add, I::GlobalSet(behind.base)] { f.instruction(&one); } }
        for one in [I::GlobalGet(r.size), I::GlobalGet(r.size), I::LocalGet(0), I::I32Add, I::GlobalSet(r.size), I::End] { f.instruction(&one); }
        code.function(&f);
        globals.global(GlobalType { val_type: ValType::I32, mutable: true, shared: false }, &ConstExpr::i32_const(r.start as i32));
        globals.global(GlobalType { val_type: ValType::I32, mutable: true, shared: false }, &ConstExpr::i32_const(r.min as i32));
    }
    // A loan: who defines the resource gets the thing itself, others a handle.
    functions.function(ty(&mut type_section, &i32s(3, 1)));
    let mut f = Function::new([]);
    for t in tables_of_owners { for one in [I::LocalGet(2), I::I32Const(t as i32), I::I32Eq, I::If(BlockType::Empty), I::LocalGet(1), I::LocalGet(0), I::Call(runtime("thing")), I::Return, I::End] { f.instruction(&one); } }
    for one in [I::LocalGet(2), I::LocalGet(1), I::LocalGet(0), I::Call(runtime("thing")), I::I32Const(0), I::Call(runtime("give")), I::End] { f.instruction(&one); }
    code.function(&f);
    functions.function(ty(&mut type_section, &i32s(0, 0)));
    let mut f = Function::new([]);
    for p in &j.parts { if let Some(s) = p.start { f.instruction(&I::Call(p.map[0][s as usize])); } }
    f.instruction(&I::End);
    code.function(&f);
    for i in 0..2 {
        functions.function(ty(&mut type_section, &i32s(0, 1)));
        let mut f = Function::new([]); f.instruction(&I::GlobalGet(kept + i)); f.instruction(&I::End); code.function(&f);
        functions.function(ty(&mut type_section, &i32s(1, 0)));
        let mut f = Function::new([]); f.instruction(&I::LocalGet(0)); f.instruction(&I::GlobalSet(kept + i)); f.instruction(&I::End); code.function(&f);
    }
    // What the game calls begins with an empty context.
    for (_, function, _) in &lifted {
        let (part, i) = match function {
            Target::Of(part, EntityIndex::Function(i)) => (*part, i.index()),
            Target::Named(part, name) => (*part, j.parts[*part].exports[name.as_str()].1 as usize),
            _ => fail("an export that no module has"),
        };
        let t = &j.parts[part].types[j.parts[part].signatures[i] as usize];
        let takes = t.params().len() as u32;
        functions.function(ty(&mut type_section, t));
        let mut f = Function::new([]);
        for one in [I::I32Const(0), I::GlobalSet(kept), I::I32Const(0), I::GlobalSet(kept + 1)] { f.instruction(&one); }
        for i in 0..takes { f.instruction(&I::LocalGet(i)); }
        f.instruction(&I::Call(j.find(function))); f.instruction(&I::End);
        code.function(&f);
    }
    // Bit 0: it may call others.
    for _ in 0..component.num_runtime_component_instances { globals.global(GlobalType { val_type: ValType::I32, mutable: true, shared: false }, &ConstExpr::i32_const(3)); }
    for _ in 0..2 { globals.global(GlobalType { val_type: ValType::I32, mutable: true, shared: false }, &ConstExpr::i32_const(0)); }

    for p in &j.parts {
        let mut n = Numbers(p);
        let mut index = p.signatures.len() - p.own[0] as usize;
        for payload in Parser::new(0).parse_all(p.wasm) {
            match payload.unwrap() {
                Payload::FunctionSection(r) => n.parse_function_section(&mut functions, r).unwrap(),
                Payload::TableSection(r) => n.parse_table_section(&mut tables, r).unwrap(),
                Payload::GlobalSection(r) => n.parse_global_section(&mut globals, r).unwrap(),
                Payload::ElementSection(r) => n.parse_element_section(&mut elements, r).unwrap(),
                Payload::CodeSectionEntry(b) => { code.function(&body(p, &j.regions, index, b)); index += 1 }
                Payload::DataSection(r) => for d in r {
                    let d = d.unwrap();
                    match d.kind {
                        wasmparser::DataKind::Passive => { data.passive(d.data.iter().copied()); }
                        wasmparser::DataKind::Active { memory_index, offset_expr } => {
                            let O::I32Const { value } = offset_expr.get_operators_reader().read().unwrap() else { fail("data at a place that is no constant") };
                            let start = j.regions[p.map[2][memory_index as usize] as usize].start;
                            data.active(0, &ConstExpr::i32_const((value as u32 + start as u32) as i32), d.data.iter().copied());
                        }
                    }
                },
                _ => {}
            }
        }
    }

    // ---- what the game sees
    let mut realloc = None;
    for (i, (name, _, options)) in lifted.iter().enumerate() {
        exports.export(name, ExportKind::Func, outside + i as u32);
        if let Some(p) = component.options[*options].post_return { exports.export(&format!("cabi_post_{name}"), ExportKind::Func, j.find(&posts[&p.index()])); }
        let m = memory_of(*options);
        if m.memory.is_some_and(|m| j.find(&memories[&m.index()]) != 0) { fail("exports of two memories") }
        if let Some(r) = m.realloc { let r = j.find(&reallocs[&r.index()]); if realloc.is_some_and(|was| was != r) { fail("two functions that give memory") } realloc = Some(r) }
    }
    if let Some(r) = realloc { exports.export("cabi_realloc", ExportKind::Func, r); }
    let mut memory = MemorySection::new();
    memory.memory(MemoryType { minimum: at >> 16, maximum: None, memory64: false, shared: false, page_size_log2: None });
    exports.export("memory", ExportKind::Memory, 0);
    let mut out = Module::new();
    out.section(&type_section).section(&import_section).section(&functions).section(&tables).section(&memory).section(&globals).section(&exports);
    if j.parts.iter().any(|p| p.start.is_some()) { out.section(&StartSection { function_index: start }); }
    out.section(&elements);
    if data_base > 0 { out.section(&wasm_encoder::DataCountSection { count: data_base }); }
    out.section(&code).section(&data);
    let out = out.finish();
    if let Some(cs) = cs {
        let file = |f: &str| f.rsplit(['/', '\\']).next().unwrap().to_string();
        let class: String = file(&cs).trim_end_matches(".cs").to_string();
        let wants: Vec<_> = imports.iter().zip(&seen).filter(|(_, s)| !s.starts_with("app:services/")).map(|(i, s)| {
            let (interface, name) = s.rsplit_once('#').unwrap();
            let letters = |t: &[wasmparser::ValType]| t.iter().map(|t| match t { wasmparser::ValType::I32 => 'i', wasmparser::ValType::I64 => 'l', wasmparser::ValType::F32 => 'f', _ => 'd' }).collect::<String>();
            csharp::Outside { interface: interface.into(), name: name.into(), ty: i.2, letters: format!("{}:{}", letters(i.4.params()), letters(i.4.results())), done: false }
        }).collect();
        let text = csharp::Writer::new(&types, names).write_all(&class, &file(&a[0]), &wants, &gives);
        std::fs::write(&cs, text).unwrap_or_else(|e| fail(&format!("{cs}: {e}")));
    }
    // Last, so that a refusal leaves no file.
    std::fs::write(&to, &out).unwrap_or_else(|e| fail(&format!("{to}: {e}")));
    println!("{} modules and {} memories in one of {} bytes; the game gives {}", j.parts.len(), j.regions.len(), out.len(), seen.join(", "));
}
