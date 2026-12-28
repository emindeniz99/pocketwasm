// A program that came after the game: it waits for a later frame, and counts its starts in a file.
fn main() -> std::io::Result<()> {
    std::thread::sleep(std::time::Duration::from_millis(20));
    let starts = std::fs::read_to_string("starts.txt").map_or(0, |text| text.len()) + 1;
    std::fs::write("starts.txt", "x".repeat(starts))?;
    println!("start {starts}");
    Ok(())
}
