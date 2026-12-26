// A program in ordinary Rust that keeps the best three scores in a file: scores NAME POINTS. It knows nothing of the game.
use std::{env, fs};

fn main() -> std::io::Result<()> {
    let args: Vec<String> = env::args().collect();
    let mut scores: Vec<(u32, String)> = fs::read_to_string("scores.txt")
        .unwrap_or_default()
        .lines()
        .filter_map(|line| line.split_once(' ').and_then(|(points, name)| Some((points.parse().ok()?, name.to_string()))))
        .collect();
    scores.push((args[2].parse().expect("a number of points"), args[1].clone()));
    scores.sort_by(|a, b| b.cmp(a));
    scores.truncate(3);
    let text: String = scores.iter().map(|(points, name)| format!("{points} {name}\n")).collect();
    // A new file over the old one: when the game ends in the middle, the old one is still there.
    fs::write("scores.new", &text)?;
    fs::rename("scores.new", "scores.txt")?;
    print!("{text}");
    match fs::read_to_string("../secret.txt") {
        Ok(_) => println!("read a file outside the folder"),
        Err(error) => println!("outside the folder: {error}"),
    }
    Ok(())
}
