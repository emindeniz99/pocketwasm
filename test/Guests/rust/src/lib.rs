// A plugin that uses every type of the class Kinds, with what wit-bindgen makes of kinds.wit. Each function gives the line of the first check that fails, or 0.
wit_bindgen::generate!({ path: "../expected/kinds.wit", world: "guest" });
mod offered;
use guest::kinds::kinds::{self as k, PointValue, PriceValue, RarityValue, SideValue, ThingValue};

macro_rules! check {
    ($($x:expr;)*) => { $(if !($x) { return line!() as i32; })* 0 };
}

fn thing(name: &str) -> ThingValue {
    ThingValue { tiny: 255, name: name.into(), large: i64::MIN, rarity: RarityValue::VeryRare, at: Some(PointValue { x: 1.5, y: -2.0 }), note: None, path: vec![PointValue { x: 0.0, y: 1.0 }; 3], is_open: true }
}

fn same(a: &ThingValue, b: &ThingValue) -> bool {
    format!("{a:?}") == format!("{b:?}")
}

#[no_mangle]
pub extern "C" fn values() -> i32 {
    let mut other = thing("größter Schild 🛡");
    other.at = None;
    other.note = Some(String::new());
    other.path.clear();
    check! {
        k::bool(true); !k::bool(false);
        k::u8(255) == 255; k::s8(-128) == -128; k::u16(65535) == 65535; k::s16(-32768) == -32768;
        k::u32(u32::MAX) == u32::MAX; k::s32(i32::MIN) == i32::MIN; k::u64(u64::MAX) == u64::MAX; k::s64(i64::MIN) == i64::MIN;
        k::f32(1.25) == 1.25; k::f64(0.1) == 0.1; k::f64(f64::NAN).is_nan();
        k::text("größter Schild 🛡") == "größter Schild 🛡"; k::text("") == ""; k::text(&"x".repeat(100_000)).len() == 100_000;
        k::bytes(&[0, 255, 7]) == [0, 255, 7]; k::bytes(&[]).is_empty();
        k::rarity(RarityValue::Rare) == RarityValue::Rare; k::side(SideValue::Middle) == SideValue::Middle; k::side(SideValue::Left) == SideValue::Left;
        k::maybe(None).is_none(); k::maybe(Some(-1)) == Some(-1); k::maybe_text(None).is_none(); k::maybe_text(Some("")) == Some(String::new());
        k::point(PointValue { x: 3.0, y: 4.0 }).y == 4.0; k::price(PriceValue { gold: 9.5 }).gold == 9.5;
        same(&k::thing(&thing("a")), &thing("a")); same(&k::thing(&other), &other);
        k::maybe_thing(None).is_none(); same(&k::maybe_thing(Some(&other)).unwrap(), &other);
        k::things(&[thing("a"), other.clone(), thing("b")]).iter().map(|t| t.name.len()).collect::<Vec<_>>() == [1, other.name.len(), 1];
        k::texts(&["a".into(), "".into(), "ü".into()]) == ["a", "", "ü"];
        k::lists(&[vec![], vec![1, 2], vec![3]]) == [vec![], vec![1, 2], vec![3]];
        k::holes(&[None, Some("x".into())]) == [None, Some("x".to_string())];
        k::rarities(&[RarityValue::Common, RarityValue::VeryRare]) == [RarityValue::Common, RarityValue::VeryRare];
        k::sides(&[SideValue::Right, SideValue::Left]) == [SideValue::Right, SideValue::Left];
        k::many("a", 1 << 40, &thing("b"), true, Some("e"), 0.5) == "a1099511627776b3Truee0.5";
        k::sixteen("a", "b", "c", "d", "e", "f", "g", "h") == "abcdefgh";
        k::seventeen("a", "b", "c", "d", "e", "f", "g", "h", true) == "abcdefghTrue";
        k::sided(SideValue::Right) == "Right 7";
        k::letters(100000).len() == 100000;
        k::optional("a", 1, None, RarityValue::Common, 0.5) == "a1-Common0.5";
    }
}

#[no_mangle]
pub extern "C" fn members() -> i32 {
    k::set_gold(50.0);
    k::say("from Rust");
    check! {
        k::gold() == 50.0; k::pay(20.0) == Ok(30.0); k::pay(31.0) == Err("not enough gold: 30".into()); k::gold() == 30.0;
        k::check(true).is_ok(); k::check(false) == Err("not good".into());
        k::best() == RarityValue::VeryRare;
    }
}

#[no_mangle]
pub extern "C" fn objects() -> i32 {
    let ada = k::find("Ada").unwrap();
    let boss = k::find("Boss").unwrap();
    ada.set_name("Ada L.");
    let made = k::make("new");
    check! {
        k::find("nobody").is_none();
        ada.name() == "Ada L."; ada.hit(30) == 70; ada.hp() == 70; boss.hit(30) == 90;
        ada.friend(&boss).name() == "Boss"; ada.friend(&made).hp() == 100;
        k::all().len() == 2; k::strength(&[&ada, &boss], Some(&made)) == 70 + 90 + 100; k::strength(&[], None) == 0;
    }
}

// Many objects, none of which stays.
#[no_mangle]
pub extern "C" fn forget(count: i32) {
    for _ in 0..count { k::make("x"); }
}

// The same sword again and again, and nobody lets go of it. The last one is let go once.
#[no_mangle]
pub extern "C" fn reads(count: i32) {
    for _ in 1..count { core::mem::forget(k::sword()) }
    drop(k::sword());
}

// Others each time.
#[no_mangle]
pub extern "C" fn leaks(count: i32) {
    for _ in 0..count { core::mem::forget(k::make("x")) }
}

#[no_mangle]
pub extern "C" fn broken() -> i32 { k::broken() }

#[no_mangle]
pub extern "C" fn nothing() { k::nothing(); }

// Answers that come at once, and one that comes later.
#[no_mangle]
pub extern "C" fn now() -> i32 {
    k::later();
    check! { k::load("now") == "page now"; }
}

#[no_mangle]
pub extern "C" fn wait() -> i32 {
    let a = k::ask("Buy?", &["yes".into(), "no".into()]);
    let b = k::ask("Sure?", &[]);
    check! { a == Some(1); b.is_none(); k::load("later") == "a page"; k::get("good") == Ok("file good".into()); k::get("bad") == Err("no such file".into()); k::soon(7) == 7; }
}

// A text that comes later. Other calls run between its coming and the look at it.
#[no_mangle]
pub extern "C" fn later() -> i32 {
    check! { k::load("later") == "a page, and nobody writes over it"; }
}

// One question, for many calls by turns.
#[no_mangle]
pub extern "C" fn ask() -> i32 {
    let words: Vec<String> = (0..50).map(|i| format!("word {i}")).collect();
    let answer = k::ask("Buy?", &words);
    check! { answer.is_none() || answer == Some(1); words.iter().enumerate().all(|(i, w)| *w == format!("word {i}")); k::soon(7) == 7; }
}

#[no_mangle]
pub extern "C" fn wait_bad() { k::load("bad"); }

// For the measurements.
#[no_mangle]
pub extern "C" fn numbers(count: i32) -> f64 {
    (0..count).map(|i| k::f64(i as f64)).sum()
}

#[no_mangle]
pub extern "C" fn texts(count: i32) -> i32 {
    (0..count).map(|_| k::text("a sword of iron").len() as i32).sum()
}

#[no_mangle]
pub extern "C" fn things(count: i32) -> i32 {
    let all = [thing("a"), thing("sword"), thing("c")];
    (0..count).map(|_| k::things(&all).len() as i32).sum()
}
