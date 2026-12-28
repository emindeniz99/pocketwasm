// smith SEED COUNT [plain|first|objects|memories|every]: random valid modules of wasm-smith with all parts of WebAssembly that the core has, without the optional ones, of version 1.0 only, or with garbage collection too, or with that and all kinds of memories. One line each: the module in base64, its imports, its exported functions.
// Imports, with ";" between: f:PARAMS:RESULTS, g:TYPE:MUTABLE, t:TYPE:MIN:MAX, m:MIN:MAX, x:PARAMS. Exports: PARAMS:RESULTS. The letters are those of the core: i l f d v r e x.
use base64::Engine;
use wasmparser::*;

struct Random(u64);
impl Random { fn next(&mut self) -> u64 { self.0 ^= self.0 << 13; self.0 ^= self.0 >> 7; self.0 ^= self.0 << 17; self.0.wrapping_mul(0x2545F4914F6CDD1D) >> 16 } }

fn letter(t: &ValType) -> char {
    match t { ValType::I32 => 'i', ValType::I64 => 'l', ValType::F32 => 'f', ValType::F64 => 'd', ValType::V128 => 'v', ValType::Ref(r) => if r.is_func_ref() && r.is_nullable() { 'r' } else if r.is_extern_ref() { 'e' } else if *r == RefType::EXNREF || *r == RefType::EXN { 'x' } else { other(r) } }
}
// a: anything of garbage collection that null can stand for, n: a reference that is never null, k: one to a function of a type, or one that only null can be.
fn other(r: &RefType) -> char {
    if !r.is_nullable() { return 'n'; }
    match r.heap_type() { HeapType::Abstract { ty: AbstractHeapType::NoFunc | AbstractHeapType::NoExtern | AbstractHeapType::NoExn, .. } => 'k', HeapType::Abstract { .. } => 'a', _ => 'k' }
}
fn letters(ts: &[ValType]) -> String { ts.iter().map(letter).collect() }

// None: JavaScript could not give what it imports.
fn describe(bytes: &[u8]) -> Option<(String, String)> {
    let (mut types, mut functions, mut imports, mut exports, mut names) = (vec![], vec![], vec![], vec![], std::collections::HashSet::new());
    for part in Parser::new(0).parse_all(bytes) {
        match part.unwrap() {
            Payload::TypeSection(s) => for group in s { for t in group.unwrap().into_types() { types.push(match t.composite_type.inner { CompositeInnerType::Func(f) => f, _ => FuncType::new([], []) }); } },
            Payload::ImportSection(s) => for i in s.into_imports() {
                let i = i.unwrap();
                if !names.insert((i.module.to_string(), i.name.to_string())) { return None; }
                imports.push(match i.ty {
                    TypeRef::Func(t) => { functions.push(t); format!("f:{}:{}", letters(types[t as usize].params()), letters(types[t as usize].results())) }
                    TypeRef::Global(g) => format!("g:{}:{}", letter(&g.content_type), g.mutable as u8),
                    TypeRef::Table(t) if t.table64 => return None,
                    TypeRef::Memory(m) if m.memory64 || m.page_size_log2.is_some() => return None,
                    TypeRef::Table(t) => format!("t:{}:{}:{}", letter(&ValType::Ref(t.element_type)), t.initial, t.maximum.map_or("".into(), |m| m.to_string())),
                    TypeRef::Memory(m) => format!("m:{}:{}", m.initial, m.maximum.map_or("".into(), |m| m.to_string())),
                    TypeRef::Tag(t) => format!("x:{}", letters(types[t.func_type_idx as usize].params())),
                    _ => return None,
                });
            },
            Payload::FunctionSection(s) => for f in s { functions.push(f.unwrap()); },
            Payload::ExportSection(s) => for e in s { let e = e.unwrap(); if e.kind == ExternalKind::Func { let t = &types[functions[e.index as usize] as usize]; exports.push(format!("{}:{}", letters(t.params()), letters(t.results()))); } },
            _ => {}
        }
    }
    let imports = imports.join(";");
    if imports.contains(|c| c == 'v' || c == 'n' || c == 'k') || imports.split(';').any(|i| !i.starts_with("x:") && i[1.min(i.len())..].contains('x')) { return None; }
    if imports.split(';').any(|i| (i.starts_with("x:") || i.starts_with("t:") || i.starts_with("g:")) && i[2..].contains('a')) { return None; }
    Some((imports, exports.join(";")))
}

fn main() {
    let a: Vec<String> = std::env::args().collect();
    // verdict FILE: the damaged modules of damage.mjs, with the verdict of wasm-tools behind them instead of V8's, for the parts that V8 does not have.
    if a[1] == "verdict" {
        // 3.0, and the proposals that the core has.
        let on = WasmFeatures::WASM3 | WasmFeatures::WIDE_ARITHMETIC | WasmFeatures::CUSTOM_PAGE_SIZES | WasmFeatures::COMPACT_IMPORTS | WasmFeatures::THREADS | WasmFeatures::MEMORY_CONTROL;
        for line in std::fs::read_to_string(&a[2]).unwrap().lines() {
            let code = line.split('\t').next().unwrap();
            let good = Validator::new_with_features(on).validate_all(&base64::engine::general_purpose::STANDARD.decode(code).unwrap()).is_ok();
            println!("{}\t{}", code, good as u8);
        }
        return;
    }
    let (seed, count, plain) = (a[1].parse::<u64>().unwrap(), a[2].parse::<usize>().unwrap(), a.get(3).map_or(false, |x| x == "plain" || x == "first"));
    // first: only what WebAssembly 1.0 has, and several results, for the interpreter that is proven.
    let first = a.get(3).map_or(false, |x| x == "first");
    // every: also what only wasmtime has and V8 does not, relaxed SIMD, wide arithmetic, pages of one byte and compact imports.
    let every = a.get(3).map_or(false, |x| x == "every");
    let memories = every || a.get(3).map_or(false, |x| x == "memories");
    let objects = memories || a.get(3).map_or(false, |x| x == "objects");
    let mut random = Random(seed.wrapping_mul(0x9E3779B97F4A7C15) | 1);
    let mut made = 0;
    while made < count {
        let size = 2000 + random.next() as usize % 20000;
        let bytes: Vec<u8> = (0..size).map(|_| random.next() as u8).collect();
        let c = wasm_smith::Config {
            simd_enabled: !plain, exceptions_enabled: !plain, tail_call_enabled: !plain, relaxed_simd_enabled: every, threads_enabled: false, memory64_enabled: memories, gc_enabled: objects, custom_page_sizes_enabled: every,
            wide_arithmetic_enabled: every, shared_everything_threads_enabled: false, compact_imports_enabled: every, extended_const_enabled: !first, reference_types_enabled: !first, multi_value_enabled: true, bulk_memory_enabled: !first,
            sign_extension_ops_enabled: !first, saturating_float_to_int_enabled: !first, canonicalize_nans: true, max_memories: if memories { 4 } else { 1 }, max_memory64_bytes: 1 << 20, max_memory32_bytes: 1 << 20, memory_max_size_required: true, max_table_elements: 200, table_max_size_required: true,
            max_imports: 8, min_funcs: 4, max_funcs: 16, max_instructions: 3000, export_everything: random.next() % 8 != 0, disallow_traps: random.next() % 2 == 0, ..Default::default()
        };
        let mut u = arbitrary::Unstructured::new(&bytes);
        let Ok(mut m) = wasm_smith::Module::new(c, &mut u) else { continue };
        if m.ensure_termination(300).is_err() { continue; }
        let b = m.to_bytes();
        let Some((imports, exports)) = describe(&b) else { continue };
        println!("{}\t{}\t{}", base64::engine::general_purpose::STANDARD.encode(&b), imports, exports);
        made += 1;
    }
}
