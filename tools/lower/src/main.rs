//! lower [-hide] [-room MB] [IN.wasm OUT.wasm]: from its input to its output without files. It makes a module that needs only WebAssembly 2.0 without SIMD of one that uses more. README.md has the rest.
mod body;
mod module;
mod plan;

use std::io::{Read, Write};

fn main() {
    let mut options = module::Options { room: 512, hide: false };
    let mut files = vec![];
    let mut a = std::env::args().skip(1);
    while let Some(x) = a.next() {
        match x.as_str() {
            "-hide" => options.hide = true,
            "-room" => options.room = a.next().and_then(|n| n.parse::<u64>().ok()).filter(|&n| n <= 2048).unwrap_or_else(|| fail("-room wants megabytes, up to 2048")) * 16,
            _ => files.push(x),
        }
    }
    let error = |e: std::io::Error| -> ! { fail(&e.to_string()) };
    match &files[..] {
        [] => {
            let mut wasm = vec![];
            std::io::stdin().read_to_end(&mut wasm).unwrap_or_else(|e| error(e));
            std::io::stdout().write_all(&module::lower(&wasm, &options)).unwrap_or_else(|e| error(e));
        }
        [from, to] => {
            let wasm = std::fs::read(from).unwrap_or_else(|e| fail(&format!("{from}: {e}")));
            std::fs::write(to, module::lower(&wasm, &options)).unwrap_or_else(|e| fail(&format!("{to}: {e}")));
        }
        _ => fail("lower [-hide] [-room MB] [IN.wasm OUT.wasm]"),
    }
}

pub fn fail(text: &str) -> ! { eprintln!("lower: {text}"); std::process::exit(1) }
