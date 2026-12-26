// What the game does not allow, and lines for its log: wasi:keyvalue at its limits, and wasi:logging.
wit_bindgen::generate!({ inline: "package game:more; world limits { include wasi:logging/imports@0.1.0-draft; include wasi:keyvalue/imports@0.2.0-draft2; }", path: ["wit/logging", "wit/keyvalue"], generate_all });
use wasi::keyvalue::{atomics, batch, store};
use wasi::logging::logging::{log, Level};

fn main() {
    let b = store::open("small").unwrap();
    println!("{:?}", b.set("large", &[7; 2000]));
    println!("{:?}", b.set(&"k".repeat(300), b""));
    println!("{:?}", batch::set_many(&b, &[("a".into(), vec![1; 400]), ("b".into(), vec![1; 700]), ("c".into(), vec![])]));
    println!("{:?} {:?}", b.exists("a"), b.exists("c"));
    println!("{:?}", b.set("a", &[1; 990]));
    b.delete("a").unwrap();
    for i in 0..5 {
        if let Err(e) = b.set(&format!("k{i}"), b"") {
            println!("{i}: {e:?}");
        }
    }
    let r = store::open("fixed").unwrap();
    println!("{:?} {:?} {:?} {:?}", r.get("x").unwrap().map(|v| v.len()), r.set("x", b""), r.delete("x"), atomics::increment(&r, "n", 1));
    let cas = atomics::Cas::new(&r, "x").unwrap();
    println!("{:?}", atomics::swap(cas, b"").err());
    for (level, text) in [(Level::Trace, "too fine"), (Level::Info, "Grüße"), (Level::Critical, "one long line")] {
        log(level, "shop", text);
    }
    for _ in 0..20 {
        log(Level::Warn, "", "again");
    }
}
