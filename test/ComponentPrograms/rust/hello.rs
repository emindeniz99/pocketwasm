use std::io::{Read, Write};
fn main() {
    println!("hello {:?}", std::env::args().collect::<Vec<_>>());
    println!("{:?}", std::env::vars().collect::<Vec<_>>());
    eprintln!("to stderr");
    let mut s = String::new(); std::io::stdin().read_to_string(&mut s).unwrap(); println!("read {:?}", s);
    std::fs::create_dir_all("/d/e").unwrap();
    std::fs::write("/d/e/x.txt", "some text").unwrap();
    std::fs::OpenOptions::new().append(true).open("/d/e/x.txt").unwrap().write_all(b" and more").unwrap();
    println!("{}", std::fs::read_to_string("/d/e/x.txt").unwrap());
    println!("{:?}", std::fs::read_dir("/d").unwrap().map(|e| e.unwrap().file_name()).collect::<Vec<_>>());
    println!("{:?} {}", std::fs::metadata("/d/e/x.txt").unwrap().is_file(), std::fs::metadata("/d/e/x.txt").unwrap().len());
    println!("{:?}", std::fs::read("/nothing").map_err(|e| e.kind()));
    std::fs::rename("/d/e/x.txt", "/d/y.txt").unwrap(); std::fs::remove_dir("/d/e").unwrap(); std::fs::remove_file("/d/y.txt").unwrap();
    let t = std::time::Instant::now(); std::thread::sleep(std::time::Duration::from_millis(30)); assert!(t.elapsed().as_millis() >= 30);
    assert!(std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_secs() > 1700000000);
    let m: std::collections::HashMap<i32, i32> = (0..10).map(|i| (i, i * i)).collect(); println!("{}", m.values().sum::<i32>());
    std::process::exit(7);
}
