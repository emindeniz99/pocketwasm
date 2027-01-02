// A plugin of a later day, in ordinary Rust: how often it was started on this phone. It knows nothing of the game.
use std::{env, fs};

fn main() {
    let visits = fs::read_to_string("visits.txt").ok().and_then(|text| text.trim().parse::<u32>().ok()).unwrap_or(0) + 1;
    match fs::write("visits.txt", visits.to_string()) {
        Ok(()) => println!("{} {visits}", option_env!("SAYS").unwrap_or("visit")),
        Err(error) => println!("it cannot keep a file: {error}"),
    }
    if visits == env!("DEEP").parse().unwrap() {
        println!("{} calls deep", deep(20000));
    }
    let _ = env::args();
}

#[inline(never)]
fn deep(n: u32) -> u32 {
    if n == 0 { 0 } else { std::hint::black_box(deep(n - 1)) + 1 }
}
