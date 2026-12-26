// Gives everything on to the game and back, so each value crosses four times.
wit_bindgen::generate!({ path: "wit", world: "types", generate_all });

use exports::test::types::both as mine;
use test::types::both as game;

struct Types;
export!(Types);

impl mine::Guest for Types {
    fn everything(x: mine::All) -> mine::All { game::everything(&x) }
    fn few(a: bool, b: i8, c: u16, d: i64, e: f32, f: f64, g: char, h: String) -> String { format!("{a} {b} {c} {d} {e} {f} {g} {h}|{}", game::few(a, b, c, d, e, f, g, &h)) }
    fn maybe(a: Option<f64>, b: Result<u8, String>, c: mine::Shape) -> (Option<f64>, mine::Shape, Result<u8, String>) { game::maybe(a, b.as_ref().map(|x| *x).map_err(|x| x.as_str()), &c) }
    fn many(a: String, b: String, c: String, d: String, e: String, f: String, g: String, h: String, i: u8, j: f64) -> Vec<String> { game::many(&a, &b, &c, &d, &e, &f, &g, &h, i, j) }
    fn small(a: i8, b: mine::Color, c: mine::Rights) -> mine::Color { game::small(a, b, c) }
    fn minus(a: i16) -> i16 { game::minus(a) }
    fn object(string: String, r: u32) -> f32 { game::object(&string, r) }
    // Each open file takes handles and gives them back.
    fn nothing() { if std::fs::read("/kept.txt").is_err() { std::fs::write("/kept.txt", "kept").unwrap(); } game::nothing() }
}
