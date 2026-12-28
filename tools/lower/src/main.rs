//! lower [-for PARTS] [-hide] [-memory] [-room MB] [-map MAP] [IN.wasm OUT.wasm]: from its input to its output without files. The program for tests; README.md shows the one that needs only Node.
use lower::{Options, PARTS, fail, lower, source_map};
use std::io::{Read, Write};

fn main() {
    let mut options = Options { room: 0, hide: false, memory: false, has: [].into_iter().collect() };
    let mut files = vec![];
    let mut map = None;
    let mut a = std::env::args().skip(1);
    while let Some(x) = a.next() {
        match x.as_str() {
            "-hide" => options.hide = true,
            "-memory" => options.memory = true,
            "-for" => { let words = a.next().unwrap_or_default(); options.has = PARTS.iter().filter(|p| words.split(' ').any(|w| w == p.0)).map(|p| p.1).collect() }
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
            std::io::stdout().write_all(&lower(&wasm, &options).wasm).unwrap_or_else(|e| error(e));
        }
        [from, to] => {
            let wasm = std::fs::read(from).unwrap_or_else(|e| fail(&format!("{from}: {e}")));
            let made = lower(&wasm, &options);
            std::fs::write(to, &made.wasm).unwrap_or_else(|e| fail(&format!("{to}: {e}")));
            if let Some(map) = map.filter(|_| !made.places.is_empty()) { std::fs::write(&map, source_map(from, &made.places)).unwrap_or_else(|e| fail(&format!("{map}: {e}"))) }
        }
        _ => fail("lower [-for PARTS] [-hide] [-memory] [-room MB] [-map MAP] [IN.wasm OUT.wasm]"),
    }
}
