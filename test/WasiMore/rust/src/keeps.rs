// Settings of the game and values that stay: wasi:config and wasi:keyvalue. run.sh brings the interfaces into the folder wit.
wit_bindgen::generate!({ inline: "package game:more; world keeps { import wasi:config/store@0.2.0-rc.1; include wasi:keyvalue/imports@0.2.0-draft2; }", path: ["wit/config", "wit/keyvalue"], generate_all });
use wasi::config::store as config;
use wasi::keyvalue::{atomics, batch, store};

fn text(v: Option<Vec<u8>>) -> String {
    v.map_or("nothing".into(), |v| String::from_utf8_lossy(&v).into_owned())
}

fn main() {
    println!("speed {:?}, colour {:?}", config::get("speed"), config::get("colour"));
    let mut all = config::get_all().unwrap();
    all.sort();
    println!("{all:?}");

    println!("another store: {:?}", store::open("secrets").err());
    let b = store::open("").unwrap();
    println!("the last time {}", text(b.get("score").unwrap()));
    b.set("score", "Grüße".as_bytes()).unwrap();
    b.set("empty", b"").unwrap();
    println!("{} {} {:?} {:?}", text(b.get("score").unwrap()), text(b.get("empty").unwrap()), b.exists("empty"), b.exists("none"));
    b.delete("empty").unwrap();
    b.delete("empty").unwrap();
    println!("{:?} {}", b.exists("empty"), text(b.get("empty").unwrap()));

    println!("{:?} {:?} {:?}", atomics::increment(&b, "wins", 3), atomics::increment(&b, "wins", -5), text(b.get("wins").unwrap()));
    println!("no number: {}", atomics::increment(&b, "score", 1).is_err());

    batch::set_many(&b, &[("a".into(), b"1".to_vec()), ("b".into(), b"2".to_vec())]).unwrap();
    let mut some: Vec<_> = batch::get_many(&b, &["a".into(), "b".into(), "c".into()]).unwrap().into_iter().map(|(k, v)| format!("{k}={}", text(v))).collect();
    some.sort();
    println!("{some:?}");
    batch::delete_many(&b, &["a".into(), "c".into()]).unwrap();
    let mut keys = b.list_keys(None).unwrap();
    keys.keys.sort();
    println!("{:?} {:?}", keys.keys, keys.cursor);

    let cas = atomics::Cas::new(&b, "b").unwrap();
    println!("{} {}", text(cas.current().unwrap()), atomics::swap(cas, b"3").is_ok());
    let (old, new) = (atomics::Cas::new(&b, "b").unwrap(), atomics::Cas::new(&b, "b").unwrap());
    println!("{}", atomics::swap(new, b"4").is_ok());
    match atomics::swap(old, b"5") {
        Err(atomics::CasError::CasFailed(again)) => println!("somebody else was first: {} {}", text(again.current().unwrap()), atomics::swap(again, b"6").is_ok()),
        r => println!("not refused: {}", r.is_ok()),
    }
    println!("{}", text(b.get("b").unwrap()));
}
