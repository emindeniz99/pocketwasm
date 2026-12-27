use std::io::Write;
// Ends with an open file: what is in it is on the disk when RunProgram ends.
fn main() {
    let mut f = std::fs::File::create("/kept.txt").unwrap();
    f.write_all(b"until the end").unwrap();
    std::mem::forget(f);
    println!("written");
}
