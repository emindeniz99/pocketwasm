// A program for WASI: arguments, environment, input, clock, random, panics and the number at the end.
use std::collections::HashMap;
use std::io::{BufRead, Write};

fn main() {
    let args: Vec<String> = std::env::args().collect();
    println!("hello {}, {} = {}", args[1], "LANG", std::env::var("LANG").unwrap_or_default());
    // The hash map takes random bytes at its start.
    let mut words: HashMap<String, i32> = HashMap::new();
    for line in std::io::stdin().lock().lines() {
        for word in line.unwrap().split(' ') { *words.entry(word.to_string()).or_insert(0) += 1; }
    }
    let mut all: Vec<_> = words.into_iter().collect();
    all.sort();
    println!("{:?}", all);
    let now = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_millis();
    println!("now {}", now);
    let start = std::time::Instant::now();
    assert!(start.elapsed().as_secs() < 100);
    println!("file: {}", std::fs::read_to_string("/etc/passwd").is_err());
    eprintln!("an error {:.3}", 2.0f64.sqrt());
    std::io::stdout().flush().unwrap();
    if args.len() > 2 { panic!("asked to"); }
    std::process::exit(7);
}
