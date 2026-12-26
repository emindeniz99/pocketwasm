// words.js in Rust.
use std::collections::HashMap;

fn number(text: &str) -> Result<u32, String> {
    text.parse::<u32>().map_err(|_| format!("no number: {text}"))
}

fn try_numbers() -> Result<(), String> {
    println!("{}", number("12")? + number("30")?);
    println!("{}", number("12x")?);
    Ok(())
}

fn main() {
    let mut counts: HashMap<String, usize> = HashMap::new();
    let mut x: u64 = 1;
    for _ in 0..20000 {
        x = x * 16807 % 2147483647;
        *counts.entry(format!("w{}", x % 500)).or_insert(0) += 1;
    }
    let mut all: Vec<_> = counts.into_iter().collect();
    all.sort_by(|a, b| b.1.cmp(&a.1).then(a.0.cmp(&b.0)));
    for (word, count) in &all[..3] {
        println!("{word} {count}");
    }
    let hash = all.iter().fold(0, |h, (word, count)| (h * 31 + count * word.len()) % 1000003);
    println!("{} words, hash {hash}", all.len());
    if let Err(e) = try_numbers() {
        println!("{e}");
    }
    println!("Grüße ✓");
}
