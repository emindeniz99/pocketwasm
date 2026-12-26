//! fits FILE...: which modules Wizer takes, and why not.
use std::collections::BTreeMap;

fn main() {
    std::panic::set_hook(Box::new(|_| {}));
    let (mut good, mut why) = (0, BTreeMap::<String, u32>::new());
    for f in std::env::args().skip(1) {
        let file = std::fs::read(&f).unwrap();
        // Wizer 52 ends in a panic for a module with exceptions of its own.
        match std::panic::catch_unwind(|| started::instrument(&file)).unwrap_or(Err("exceptions: a panic".into())) {
            Ok(_) => good += 1,
            Err(e) => {
                let e = if e.contains("validation") { "validation: ".to_string() + e.split(" (at").next().unwrap() } else { e };
                eprintln!("{}: {e}", f.rsplit('/').next().unwrap());
                *why.entry(e).or_default() += 1;
            }
        }
    }
    println!("{good} fit");
    for (e, n) in why {
        println!("{n} {e}");
    }
}
