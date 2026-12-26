//! lower [-hide] [-room MB] [-map MAP] [IN.wasm OUT.wasm]: from its input to its output without files. It makes a module that needs only WebAssembly 2.0 without SIMD of one that uses more. README.md has the rest.
mod body;
mod module;
mod plan;

use std::io::{Read, Write};

fn main() {
    let mut options = module::Options { room: 512, hide: false };
    let mut files = vec![];
    let mut map = None;
    let mut a = std::env::args().skip(1);
    while let Some(x) = a.next() {
        match x.as_str() {
            "-hide" => options.hide = true,
            "-map" => map = a.next(),
            "-room" => options.room = a.next().and_then(|n| n.parse::<u64>().ok()).filter(|&n| n <= 2048).unwrap_or_else(|| fail("-room wants megabytes, up to 2048")) * 16,
            _ => files.push(x),
        }
    }
    let error = |e: std::io::Error| -> ! { fail(&e.to_string()) };
    match &files[..] {
        [] => {
            let mut wasm = vec![];
            std::io::stdin().read_to_end(&mut wasm).unwrap_or_else(|e| error(e));
            std::io::stdout().write_all(&module::lower(&wasm, &options).wasm).unwrap_or_else(|e| error(e));
        }
        [from, to] => {
            let wasm = std::fs::read(from).unwrap_or_else(|e| fail(&format!("{from}: {e}")));
            let made = module::lower(&wasm, &options);
            std::fs::write(to, &made.wasm).unwrap_or_else(|e| fail(&format!("{to}: {e}")));
            if let Some(map) = map { std::fs::write(&map, source_map(from, &made.places)).unwrap_or_else(|e| fail(&format!("{map}: {e}"))) }
        }
        _ => fail("lower [-hide] [-room MB] [-map MAP] [IN.wasm OUT.wasm]"),
    }
}

/// A source map whose source is the old module: like all maps of WebAssembly it has one line, and a column is a place in the file.
fn source_map(from: &str, places: &[(u64, u64)]) -> String {
    const DIGITS: &[u8] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    let mut s = String::new();
    let mut number = |x: i64| {
        let mut x = if x < 0 { (-x) << 1 | 1 } else { x << 1 };
        loop { let more = x > 31; s.push(DIGITS[(x & 31) as usize | (more as usize) << 5] as char); x >>= 5; if !more { break } }
        s.len()
    };
    let (mut column, mut old) = (0, 0);
    let mut ends = vec![];
    for &(a, b) in places { number(a as i64 - column); number(0); number(0); ends.push(number(b as i64 - old)); (column, old) = (a as i64, b as i64) }
    let mut mappings = String::with_capacity(s.len() + ends.len());
    let mut at = 0;
    for e in ends { if at > 0 { mappings.push(',') } mappings.push_str(&s[at..e]); at = e }
    let name: String = std::path::Path::new(from).file_name().map(|n| n.to_string_lossy()).unwrap_or_default().chars().filter(|c| *c != '"' && *c != '\\' && *c >= ' ').collect();
    format!("{{\"version\":3,\"sources\":[\"{name}\"],\"names\":[],\"mappings\":\"{mappings}\"}}")
}

pub fn fail(text: &str) -> ! { eprintln!("lower: {text}"); std::process::exit(1) }
