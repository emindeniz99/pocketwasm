//! The partner with the race, in Rust. wit: the folder that run.sh writes.
wit_bindgen::generate!({ path: "wit", world: "race", generate_all });
use guest::{game::game, race::race};
use std::cell::RefCell;

thread_local! { static CARS: RefCell<Vec<(i32, String)>> = RefCell::new((0..50).map(|i| (i, format!("car {i}"))).collect()); }

#[no_mangle]
pub extern "C" fn frame(n: i32) -> i32 {
    let hero = game::make();
    let mut r = hero.heal(1) + game::gold() + race::lap(1) + race::driver().hp();
    CARS.with_borrow_mut(|cars| {
        for (at, _) in cars.iter_mut() { *at = at.wrapping_mul(31).wrapping_add(n); }
        cars.sort();
        r += format!("{} {}", cars[0].1, n).len() as i32;
    });
    r
}
#[no_mangle]
pub extern "C" fn answer(x: i32) -> i32 { x * 3 }
#[no_mangle]
pub extern "C" fn hire() -> i32 { let h = game::make(); let n = h.handle() as i32; std::mem::forget(h); n }
#[no_mangle]
pub extern "C" fn burn(_x: i32) -> i32 { loop { std::hint::black_box(0); } }
#[no_mangle]
pub extern "C" fn trap(_x: i32) -> i32 { panic!("the race broke") }
#[no_mangle]
pub extern "C" fn fill(_x: i32) -> i32 { let mut all = Vec::new(); loop { all.push(vec![1u8; 1 << 20]); } }
#[no_mangle]
pub extern "C" fn partner(who: i32, x: i32) -> i32 { game::ask_partner(who, x).unwrap_or_else(|e| { game::say(&e); -1 }) }
#[no_mangle]
pub extern "C" fn call(who: i32, x: i32) -> i32 { game::call_partner(who, x) }
#[no_mangle]
pub extern "C" fn event(_n: i32) -> i32 { game::ask("race?").len() as i32 }
