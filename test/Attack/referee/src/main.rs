// referee FILE: runs the modules that smith/ wrote in wasmtime, and prints what smith.mjs prints for V8, so that Smith.cs compares with either. A fourth column of FILE is left out.
use base64::Engine as _;
use std::sync::atomic::{AtomicI32, Ordering};
use std::sync::Arc;
use wasmtime::*;

const NUMBERS: [i32; 8] = [0, 1, -1, 7, 65535, 2147483647, -2147483648, 100];

fn value(t: &ValType, k: i32) -> Val {
    let x = NUMBERS[(k & 7) as usize];
    match t {
        ValType::I32 => Val::I32(x),
        ValType::I64 => Val::I64(x as i64),
        ValType::F32 => Val::F32(((x as f64 / 2.0) as f32).to_bits()),
        ValType::F64 => Val::F64((x as f64 / 2.0).to_bits()),
        _ => Val::default_for_ty(t).expect("a reference that is never null"),
    }
}

fn bits(v: &Val) -> String {
    match v {
        Val::I32(x) => x.to_string(),
        Val::I64(x) => x.to_string(),
        Val::F32(x) => if f32::from_bits(*x).is_nan() { "nan".into() } else { (*x as i32).to_string() },
        Val::F64(x) => if f64::from_bits(*x).is_nan() { "nan".into() } else { (*x as i64).to_string() },
        Val::FuncRef(Some(_)) => "function".into(),
        Val::FuncRef(None) | Val::ExternRef(None) | Val::AnyRef(None) | Val::ExnRef(None) => "null".into(),
        _ => "other".into(),
    }
}

// JavaScript cannot tell a float from a whole number, and sees a small number in a reference as a number.
fn global(store: &mut Store<()>, v: &Val) -> String {
    let float = |x: f64| if x.is_nan() { "nan".into() } else if x == x.floor() && (-2147483648.0..2147483648.0).contains(&x) { (x as i64).to_string() } else { "f".to_string() };
    match v {
        Val::V128(_) | Val::ExnRef(_) => "-".into(),
        Val::F32(x) => float(f32::from_bits(*x) as f64),
        Val::F64(x) => float(f64::from_bits(*x)),
        Val::AnyRef(Some(r)) => match r.to_rooted(&mut *store).unwrap().as_i31(&*store) { Ok(Some(x)) => x.get_i32().to_string(), _ => "other".into() },
        Val::ExternRef(Some(r)) => match r.to_rooted(&mut *store).and_then(|r| AnyRef::convert_extern(&mut *store, r)) { Ok(x) => global(store, &Val::AnyRef(Some(x.into()))), _ => "other".into() },
        _ => bits(v),
    }
}

fn why(e: &Error) -> String {
    if e.downcast_ref::<ThrownException>().is_some() { return "exception".into(); }
    match e.downcast_ref::<Trap>() {
        Some(Trap::UnreachableCodeReached) => "unreachable".into(),
        Some(Trap::IntegerDivisionByZero) => "zero".into(),
        Some(Trap::IntegerOverflow) | Some(Trap::BadConversionToInteger) => "overflow".into(),
        Some(Trap::HeapMisaligned) => "unaligned".into(),
        Some(Trap::MemoryOutOfBounds) => "memory".into(),
        Some(Trap::TableOutOfBounds) => "table".into(),
        Some(Trap::IndirectCallToNull) | Some(Trap::BadSignature) => "call".into(),
        Some(Trap::NullReference) => "null".into(),
        Some(Trap::ArrayOutOfBounds) => "array".into(),
        Some(Trap::CastFailure) => "cast".into(),
        Some(Trap::StackOverflow) => "stack".into(),
        Some(Trap::AllocationTooLarge) => "large".into(),
        _ => format!("?{:#}", e).replace(['\n', '\t', '|'], " "),
    }
}

fn run(engine: &Engine, code: &str, wants: &str, gives: &str) -> Result<String, Error> {
    let module = Module::new(engine, base64::engine::general_purpose::STANDARD.decode(code).unwrap())?;
    let mut store = Store::new(engine, ());
    let calls = Arc::new(AtomicI32::new(0));
    let (mut imports, mut own) = (vec![], vec![]);
    let wants: Vec<&str> = wants.split(';').filter(|x| !x.is_empty()).collect();
    for (k, i) in module.imports().enumerate() {
        let _ = wants[k];
        let x: Extern = match i.ty() {
            ExternType::Func(t) => {
                let (calls, results) = (calls.clone(), t.results().collect::<Vec<_>>());
                Func::new(&mut store, t, move |_, _, out| {
                    let n = calls.fetch_add(1, Ordering::Relaxed) + 1;
                    for (j, t) in results.iter().enumerate() { out[j] = value(t, n + j as i32); }
                    Ok(())
                }).into()
            }
            ExternType::Global(t) => { let v = value(t.content(), k as i32); Global::new(&mut store, t, v)?.into() }
            ExternType::Table(t) => { let v = Ref::null(&t.element().heap_type()); Table::new(&mut store, t, v)?.into() }
            ExternType::Memory(t) => Memory::new(&mut store, t)?.into(),
            ExternType::Tag(t) => Tag::new(&mut store, &t)?.into(),
        };
        own.push(x.clone());
        imports.push(x);
    }
    let mut out: Vec<String> = vec![];
    let one = match Instance::new(&mut store, &module, &imports) {
        Ok(one) => { out.push("starts".into()); Some(one) }
        Err(e) => { out.push(why(&e)); None }
    };
    let gives: Vec<&str> = gives.split(';').collect();
    let mut k = 0;
    if let Some(one) = one {
        for e in module.exports() {
            let ExternType::Func(t) = e.ty() else { continue };
            let (takes, results) = gives[k].split_once(':').unwrap();
            k += 1;
            if takes.contains(['v', 'x', 'n']) || results.contains(['v', 'x']) { out.push("-".into()); continue; }
            let f = one.get_func(&mut store, e.name()).unwrap();
            let arguments: Vec<Val> = t.params().enumerate().map(|(j, t)| value(&t, (k + j) as i32)).collect();
            let mut got = vec![Val::I32(0); t.results().len()];
            out.push(match f.call(&mut store, &arguments, &mut got) {
                Ok(()) => got.iter().map(bits).collect::<Vec<_>>().join(" "),
                Err(e) => { let _ = store.take_pending_exception(); why(&e) }
            });
        }
        for e in module.exports() { own.push(one.get_export(&mut store, e.name()).unwrap()); }
    }
    for x in own {
        match x {
            Extern::Memory(m) => {
                let (mut h, bytes) = (17i32, m.data(&store));
                for w in bytes.chunks_exact(4) { h = (h ^ i32::from_le_bytes(w.try_into().unwrap())).wrapping_mul(0x01000193).wrapping_add(((h as u32) >> 15) as i32); }
                out.push(format!("m{}:{}", bytes.len() / 65536, h));
            }
            Extern::SharedMemory(m) => {
                let (mut h, bytes) = (17i32, m.data().iter().map(|x| unsafe { *x.get() }).collect::<Vec<u8>>());
                for w in bytes.chunks_exact(4) { h = (h ^ i32::from_le_bytes(w.try_into().unwrap())).wrapping_mul(0x01000193).wrapping_add(((h as u32) >> 15) as i32); }
                out.push(format!("m{}:{}", bytes.len() / 65536, h));
            }
            Extern::Table(t) => out.push(format!("t{}", t.size(&store))),
            Extern::Global(g) => { let v = g.get(&mut store); out.push(format!("g{}", global(&mut store, &v))) }
            _ => {}
        }
    }
    out.push(format!("c{}", calls.load(Ordering::Relaxed)));
    Ok(out.join("|"))
}

fn main() {
    let mut c = Config::new();
    c.wasm_gc(true).wasm_function_references(true).wasm_exceptions(true).wasm_tail_call(true).wasm_multi_memory(true).wasm_memory64(true).wasm_simd(true).wasm_relaxed_simd(true).relaxed_simd_deterministic(true).wasm_wide_arithmetic(true).wasm_custom_page_sizes(true).wasm_compact_imports(true).wasm_threads(true).shared_memory(true);
    // As much stack as the main thread of Node has here, and few bytes for a memory that only some pages of are used.
    c.max_wasm_stack(1 << 20).memory_reservation(1 << 21).memory_guard_size(1 << 16).cranelift_opt_level(OptLevel::None);
    let engine = Engine::new(&c).unwrap();
    for line in std::fs::read_to_string(std::env::args().nth(1).unwrap()).unwrap().lines() {
        let p: Vec<&str> = line.split('\t').collect();
        let got = run(&engine, p[0], p[1], p[2]).unwrap_or_else(|e| format!("refused {}", format!("{:#}", e).replace(['\n', '\t', '|'], " ")));
        println!("{}\t{}\t{}\t{}", p[0], p[1], p[2], got);
    }
}
