//! proposal [[-lower] IN OUT]: calls of stacks-1 for the instructions of the stack switching proposal, as tools/lower makes them, and with -lower all that it does. Without -lower several modules share the glue, which it writes when there are no names.
use std::io::Write;

fn main() {
    let a: Vec<String> = std::env::args().skip(1).collect();
    match &a.iter().map(|x| x.as_str()).collect::<Vec<_>>()[..] {
        [] => std::io::stdout().write_all(lower::switching::glue()).unwrap(),
        ["-lower", from, to] => std::fs::write(to, lower::lower(&std::fs::read(from).unwrap(), &lower::Options { room: 0, hide: true, memory: false, has: [].into_iter().collect() }).wasm).unwrap(),
        [from, to] => std::fs::write(to, lower::switching::calls(&std::fs::read(from).unwrap(), true).0).unwrap(),
        _ => panic!("proposal [[-lower] IN OUT]"),
    }
}
