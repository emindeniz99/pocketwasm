// What the plugin offers to the class Echo in C#: each value goes back as it came.
wit_bindgen::generate!({ path: "../expected/echo.wit", world: "guest" });
use exports::guest::echo::echo::*;
use std::sync::atomic::{AtomicI32, Ordering};

struct Plugin;
export!(Plugin);

static TOLD: AtomicI32 = AtomicI32::new(0);

macro_rules! same {
    ($($name:ident: $type:ty;)*) => { $(fn $name(x: $type) -> $type { x })* };
}

impl Guest for Plugin {
    same! {
        bool: bool; u8: u8; s8: i8; u16: u16; s16: i16; u32: u32; s32: i32; u64: u64; s64: i64; f32: f32; f64: f64;
        text: String; bytes: Vec<u8>; rarity: RarityValue; side: SideValue; maybe: Option<i32>; maybe_text: Option<String>;
        point: PointValue; price: PriceValue; thing: ThingValue; maybe_thing: Option<ThingValue>; things: Vec<ThingValue>;
        texts: Vec<String>; lists: Vec<Vec<i32>>;
    }

    fn many(a: String, m: i64, r: ThingValue, to: bool, all: Option<String>, result: f64) -> String {
        format!("{a}{m}{}{}{to}{}{result}", r.name, r.path.len(), all.unwrap_or("none".into()))
    }

    fn tell(text: String) {
        TOLD.fetch_add(text.len() as i32, Ordering::Relaxed);
    }

    fn told() -> i32 {
        TOLD.load(Ordering::Relaxed)
    }

    fn pay(price: f64) -> Result<f64, String> {
        if price > 100.0 { Err("not enough gold: 97".into()) } else { Ok(100.0 - price) }
    }

    fn check(good: bool) -> Result<(), String> {
        if good { Ok(()) } else { Err("not good".into()) }
    }
}
