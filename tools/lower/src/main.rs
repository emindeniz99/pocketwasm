//! lower [IN.wasm OUT.wasm]: from its input to its output without them. It makes a module that needs only WebAssembly 2.0 without SIMD of one that uses garbage collection, typed references, exceptions or tail calls. README.md has the rest.
mod body;
mod module;
mod plan;

use std::io::{Read, Write};

fn main() {
    let a: Vec<String> = std::env::args().skip(1).collect();
    if a.is_empty() {
        let mut wasm = vec![];
        std::io::stdin().read_to_end(&mut wasm).unwrap_or_else(|e| fail(&e.to_string()));
        return std::io::stdout().write_all(&module::lower(&wasm, 512)).unwrap_or_else(|e| fail(&e.to_string()));
    }
    if a.len() != 2 { fail("lower [IN.wasm OUT.wasm]") }
    let wasm = std::fs::read(&a[0]).unwrap_or_else(|e| fail(&format!("{}: {e}", a[0])));
    std::fs::write(&a[1], module::lower(&wasm, 512)).unwrap_or_else(|e| fail(&format!("{}: {e}", a[1])));
}

pub fn fail(text: &str) -> ! { eprintln!("lower: {text}"); std::process::exit(1) }
