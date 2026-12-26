// What a program of WASI 0.3 reaches with its files, one line for each try. The same in wasmtime, with one folder that has a, sub/in and nothing else.
extern crate wit_bindgen;
wit_bindgen::generate!({ inline: r"
  package test:test;
  world test { include wasi:filesystem/imports@0.3.3; include wasi:cli/command@0.3.3; }
", features:["clocks-timezone"], generate_all });
use wasi::filesystem::types::*;
struct Component; export!(Component);
fn show<T>(name: &str, r: Result<T, ErrorCode>) -> Option<T> { match r { Ok(x) => { println!("{name}: ok"); Some(x) } Err(e) => { println!("{name}: {e:?}"); None } } }
async fn write(d: &Descriptor, bytes: &[u8], at: u64) -> Result<(), ErrorCode> { let (mut tx, rx) = wit_stream::new(); let end = d.write_via_stream(rx, at); let (r, _) = futures::join!(async { end.await }, async { tx.write_all(bytes.to_vec()).await; drop(tx); }); r }
async fn read(d: &Descriptor, at: u64) -> (usize, String) { let (rx, end) = d.read_via_stream(at); let b = rx.collect().await; (b.len(), format!("{:?}", end.await)) }
impl exports::wasi::cli::run::Guest for Component { async fn run() -> Result<(), ()> {
    let all = wasi::filesystem::preopens::get_directories(); println!("folders {}", all.len()); let root = &all[0].0;
    let none = PathFlags::empty(); let (r, w, m) = (DescriptorFlags::READ, DescriptorFlags::WRITE, DescriptorFlags::MUTATE_DIRECTORY);
    let long = "x/".repeat(3000) + "y"; let wide = "ü".repeat(300);
    for path in ["..", "../x", "/", "/a", "//a", "sub/../../x", "sub/../..", "", ".", "./a", "a/", "a/.", "a/..", "sub/..", "a\0b", "a\0", "C:\\x", "..\\x", "sub\\in", "NUL", "index.0", "index.1", "1", "2", long.as_str(), wide.as_str()] {
        let label: String = path.chars().take(20).collect();
        show(&format!("open {label:?}"), root.open_at(none, path.into(), OpenFlags::empty(), r).await); show(&format!("stat {label:?}"), root.stat_at(none, path.into()).await);
    }
    for path in ["../new", "/new", "sub/../../new", "new\0", "", "..", "a/new"] {
        show(&format!("create {path:?}"), root.open_at(none, path.into(), OpenFlags::CREATE, r | w).await); show(&format!("folder {path:?}"), root.create_directory_at(path.into()).await);
        show(&format!("rename to {path:?}"), root.rename_at("a".into(), root, path.into()).await); show(&format!("delete {path:?}"), root.unlink_file_at(path.into()).await); show(&format!("delete folder {path:?}"), root.remove_directory_at(path.into()).await);
        show(&format!("symlink {path:?}"), root.symlink_at("..".into(), path.into()).await); show(&format!("read link {path:?}"), root.readlink_at(path.into()).await);
    }
    if let Some(sub) = show("sub to read", root.open_at(none, "sub".into(), OpenFlags::DIRECTORY, r).await) {
        show("up from it", sub.open_at(none, "../a".into(), OpenFlags::empty(), r).await); show("make a file in it", sub.open_at(none, "made".into(), OpenFlags::CREATE, r | w).await);
        println!("flags {:?}", sub.get_flags().await);
        show("its folder goes away while it is open", root.rename_at("sub".into(), root, "moved".into()).await);
    }
    if let Some(a) = show("a to read", root.open_at(none, "a".into(), OpenFlags::empty(), r).await) {
        show("write", write(&a, b"zz", 0).await); show("size", a.set_size(1).await); println!("read {:?}", read(&a, 0).await); println!("read behind the end {:?}", read(&a, 1 << 40).await); println!("read at the last number {:?}", read(&a, u64::MAX).await);
        let (rx, end) = a.read_via_stream(0); drop(rx); println!("a read that nobody takes {:?}", end.await.is_ok()); let (rx, end) = a.read_via_stream(0); drop(end); println!("without its end {}", rx.collect().await.len());
        let (rx, end) = a.read_via_stream(0); drop(a); println!("stream of a closed file {} {:?}", rx.collect().await.len(), end.await);
    }
    if let Some(a) = show("a to write", root.open_at(none, "a".into(), OpenFlags::empty(), w).await) {
        println!("read {:?}", read(&a, 0).await); show("write", write(&a, b"new", 0).await); show("goes while it is open", root.unlink_file_at("a".into()).await); show("write into it", write(&a, b"more", 5).await); println!("size {:?}", a.stat().await.map(|s| s.size));
        show("is it back", root.stat_at(none, "a".into()).await);
    }
    let mut open = vec![]; let mut end = String::new(); for _ in 0..100 { match root.open_at(none, "b".into(), OpenFlags::CREATE, r | w).await { Ok(d) => open.push(d), Err(e) => { end = format!("{e:?}"); break; } } } println!("open at once {} {end}", open.len());
    let (rx, end) = root.read_directory(); let mut names: Vec<_> = rx.collect().await.into_iter().map(|e| e.name).collect(); names.sort(); println!("there {names:?} {:?}", end.await);
    Ok(()) } }
fn main() { unreachable!() }
