// A program for the trial (Trial.cs): what WASI's part in the core answers. rustc --target wasm32-wasip1 -O
use std::io::{Read, Write};
fn main() {
    let mut text = String::new();
    std::io::stdin().read_to_string(&mut text).unwrap();
    let now = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_secs();
    println!("{:?} {:?} {:?} {}", std::env::args().collect::<Vec<_>>(), std::env::var("GAME"), text, now > 1_700_000_000);
    std::io::stderr().write_all(b"an error\n").unwrap();
    println!("{:?}", std::fs::read("nothing.txt").map_err(|e| e.kind()));
    std::process::exit(7);
}
