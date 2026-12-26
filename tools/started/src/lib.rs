//! Wizer without its engine: the module runs elsewhere, in Node or in the core, and this makes a module of what it left. Between the two calls somebody starts the module that `instrument` gives.
use std::future::Future;
use std::pin::pin;
use std::task::{Context, Poll, Waker};
use wasmtime_wizer::{InstanceState, SnapshotVal, ValType, Wizer};

/// What a running module has, by the names that Wizer gives its globals and memories.
pub trait State {
    /// The bits of the value. KIND: 0 to 3 for i32, i64, f32, f64.
    fn global(&mut self, name: &str, kind: i32) -> i64;
    fn memory(&mut self, name: &str) -> Vec<u8>;
}

struct Around<S>(S, Option<(String, Vec<u8>)>);

impl<S: State + Send> InstanceState for Around<S> {
    async fn global_get(&mut self, name: &str, kind: ValType) -> SnapshotVal {
        match kind {
            ValType::I32 => SnapshotVal::I32(self.0.global(name, 0) as i32),
            ValType::I64 => SnapshotVal::I64(self.0.global(name, 1)),
            ValType::F32 => SnapshotVal::F32(self.0.global(name, 2) as u32),
            ValType::F64 => SnapshotVal::F64(self.0.global(name, 3) as u64),
            _ => unreachable!("instrument refuses the others"),
        }
    }

    async fn memory_contents(&mut self, name: &str, contents: impl FnOnce(&[u8]) + Send) {
        // Wizer asks twice, to look for what is not 0 and to take it.
        if self.1.as_ref().is_none_or(|m| m.0 != name) {
            self.1 = Some((name.into(), self.0.memory(name)));
        }
        contents(&self.1.as_ref().unwrap().1)
    }
}

fn wizer() -> Wizer {
    let mut w = Wizer::new();
    w.init_func("_initialize");
    w
}

pub fn instrument(file: &[u8]) -> Result<Vec<u8>, String> {
    // Wizer 52 ends in a panic for a tag from outside.
    for part in wasmparser::Parser::new(0).parse_all(file) {
        match part {
            Ok(wasmparser::Payload::ImportSection(imports)) => {
                if imports.into_imports().flatten().any(|i| matches!(i.ty, wasmparser::TypeRef::Tag(_))) {
                    return Err("imported tags are not supported".into());
                }
            }
            // Neither JavaScript nor C# can read one.
            Ok(wasmparser::Payload::GlobalSection(globals)) => {
                if globals.into_iter().flatten().any(|g| g.ty.mutable && g.ty.content_type == wasmparser::ValType::V128) {
                    return Err("a global of 128 bits that changes".into());
                }
            }
            _ => {}
        }
    }
    wizer().instrument(file).map(|x| x.1).map_err(|e| format!("{e:#}"))
}

pub fn snapshot(file: &[u8], state: impl State + Send) -> Result<Vec<u8>, String> {
    let w = wizer();
    let module = w.instrument(file).map_err(|e| format!("{e:#}"))?.0;
    let mut around = Around(state, None);
    // Nothing here waits.
    match pin!(w.snapshot(&module, &mut around)).poll(&mut Context::from_waker(Waker::noop())) {
        Poll::Ready(r) => r.map_err(|e| format!("{e:#}")),
        Poll::Pending => unreachable!(),
    }
}

/// The same for a game: files go in and out through the memory, and the state comes from three functions.
#[cfg(target_arch = "wasm32")]
mod game {
    use super::State;
    use std::alloc::{Layout, alloc, dealloc};

    #[link(wasm_import_module = "state")]
    unsafe extern "C" {
        fn global(name: *const u8, length: usize, kind: i32) -> i64;
        fn size(name: *const u8, length: usize) -> usize;
        fn read(name: *const u8, length: usize, to: *mut u8);
    }

    struct Game;

    impl State for Game {
        fn global(&mut self, name: &str, kind: i32) -> i64 {
            unsafe { global(name.as_ptr(), name.len(), kind) }
        }
        fn memory(&mut self, name: &str) -> Vec<u8> {
            unsafe {
                let mut all = vec![0; size(name.as_ptr(), name.len())];
                read(name.as_ptr(), name.len(), all.as_mut_ptr());
                all
            }
        }
    }

    fn give(r: Result<Vec<u8>, String>) -> u64 {
        let (good, bytes) = match r {
            Ok(b) => (0, b),
            Err(e) => (1, e.into_bytes()),
        };
        let bytes = Box::leak(bytes.into_boxed_slice());
        (bytes.len() as u64) << 33 | good << 32 | bytes.as_ptr() as u64
    }

    #[unsafe(no_mangle)]
    pub extern "C" fn room(length: usize) -> *mut u8 {
        unsafe { alloc(Layout::from_size_align_unchecked(length.max(1), 1)) }
    }
    /// The place of the result, bit 32 when it is the text of an error, and its length from bit 33 on.
    #[unsafe(export_name = "instrument")]
    pub extern "C" fn instrument(file: *const u8, length: usize) -> u64 {
        give(super::instrument(unsafe { std::slice::from_raw_parts(file, length) }))
    }
    #[unsafe(export_name = "snapshot")]
    pub extern "C" fn snapshot(file: *const u8, length: usize) -> u64 {
        give(super::snapshot(unsafe { std::slice::from_raw_parts(file, length) }, Game))
    }
    #[unsafe(no_mangle)]
    pub extern "C" fn done(at: *mut u8, length: usize) {
        unsafe { dealloc(at, Layout::from_size_align_unchecked(length.max(1), 1)) }
    }
}
