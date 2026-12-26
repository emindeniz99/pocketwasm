// What a program of WASI 0.2 reaches with its files. Prints one line for each try; the same in wasmtime, with one folder that has a, sub/in and nothing else.
use wasip2::filesystem::{preopens, types::*};
fn show<T>(name: &str, r: Result<T, ErrorCode>) -> Option<T> { match r { Ok(x) => { println!("{name}: ok"); Some(x) } Err(e) => { println!("{name}: {e:?}"); None } } }
fn main() {
    let all = preopens::get_directories();
    println!("folders {}", all.len());
    let (root, name) = &all[0];
    println!("named {name}, flags {:?}", root.get_flags());
    let none = PathFlags::empty();
    let r = DescriptorFlags::READ; let w = DescriptorFlags::WRITE; let m = DescriptorFlags::MUTATE_DIRECTORY;
    let long = "x/".repeat(3000) + "y"; let wide = "ü".repeat(300);
    for path in ["..", "../x", "/", "/a", "//a", "sub/../../x", "sub/../..", "", ".", "./a", "a/", "a/.", "a/..", "sub/..", "a\0b", "a\0", "C:\\x", "..\\x", "sub\\in", "NUL", "index.0", "index.1", "1", "2", long.as_str(), wide.as_str()] {
        let label: String = path.chars().take(20).collect();
        show(&format!("open {label:?}"), root.open_at(none, path, OpenFlags::empty(), r));
        show(&format!("stat {label:?}"), root.stat_at(none, path));
    }
    for path in ["../new", "/new", "sub/../../new", "new\0", "", ".", "..", "a/new"] {
        show(&format!("create {path:?}"), root.open_at(none, path, OpenFlags::CREATE, r | w));
        show(&format!("folder {path:?}"), root.create_directory_at(path));
        show(&format!("rename to {path:?}"), root.rename_at("a", root, path));
        show(&format!("link {path:?}"), root.link_at(none, "a", root, path).or_else(|e| if e == ErrorCode::Unsupported { Err(e) } else { Err(e) }));
    }
    // A folder that was opened without the right to change it.
    if let Some(sub) = show("sub to read", root.open_at(none, "sub", OpenFlags::DIRECTORY, r)) {
        println!("flags {:?}", sub.get_flags());
        show("make a file in it", sub.open_at(none, "made", OpenFlags::CREATE, r | w));
        show("make a folder in it", sub.create_directory_at("folder"));
        show("write a file in it", sub.open_at(none, "in", OpenFlags::empty(), r | w));
        show("empty a file in it", sub.open_at(none, "in", OpenFlags::TRUNCATE, r | w));
        show("rename in it", sub.rename_at("in", &sub, "out"));
        show("rename out of it", sub.rename_at("in", root, "out"));
        show("rename into it", root.rename_at("a", &sub, "b"));
        show("and back", sub.rename_at("b", root, "a")); show("and back", sub.rename_at("out", &sub, "in"));
        show("times in it", sub.set_times_at(none, "in", NewTimestamp::Now, NewTimestamp::Now));
        show("delete in it", sub.unlink_file_at("in"));
        show("up from it", sub.open_at(none, "../a", OpenFlags::empty(), r));
        show("open with more rights than it has", sub.open_at(none, ".", OpenFlags::DIRECTORY, r | m).map(|d| println!("  flags {:?}", d.get_flags())));
    }
    // A file that was opened to read.
    if let Some(a) = show("a to read", root.open_at(none, "a", OpenFlags::empty(), r)) {
        println!("flags {:?}", a.get_flags());
        show("write", a.write(b"zz", 0)); show("size", a.set_size(1)); show("times", a.set_times(NewTimestamp::Now, NewTimestamp::Now));
        show("stream to write", a.write_via_stream(0)).map(|s| println!("  {:?}", s.blocking_write_and_flush(b"yy").map_err(|e| format!("{}", matches!(e, wasip2::io::streams::StreamError::Closed)))));
        show("read behind the end", a.read(10, 1 << 40)).map(|x| println!("  {} {}", x.0.len(), x.1));
        show("read much", a.read(u64::MAX, 0)).map(|x| println!("  {}", x.0.len()));
        show("a folder in a file", a.open_at(none, "x", OpenFlags::CREATE, w));
    }
    if let Some(a) = show("a to write", root.open_at(none, "a", OpenFlags::empty(), w)) {
        show("read", a.read(10, 0)); show("write far away", a.write(b"x", 1 << 62)); show("size huge", a.set_size(1 << 62)); show("write", a.write(b"new", 0));
        show("goes while it is open", root.unlink_file_at("a"));
        show("write into it", a.write(b"more", 0)); show("stat of it", a.stat()).map(|s| println!("  {}", s.size));
        let s = a.write_via_stream(0).ok(); drop(a); if let Some(s) = s { println!("stream of a closed file {:?}", s.blocking_write_and_flush(b"later").is_ok()); }
        show("is it back", root.stat_at(none, "a"));
    }
    for (n, _) in std::fs::read_dir("/").unwrap().map(|x| (x.unwrap().file_name(), 0)).collect::<std::collections::BTreeMap<_, _>>() { println!("there: {n:?}"); }
    for (n, _) in std::fs::read_dir("/sub").unwrap().map(|x| (x.unwrap().file_name(), 0)).collect::<std::collections::BTreeMap<_, _>>() { println!("there: sub/{n:?}"); }
}
