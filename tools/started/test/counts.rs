// A program in Rust whose start does much: it fills lists, a map and a tree in memory that it takes, and variables of each kind. The checks say what is left of it.
use std::cell::RefCell;
use std::collections::{BTreeMap, HashMap};

#[derive(Default)]
struct Game { list: Vec<u32>, names: HashMap<String, usize>, tree: BTreeMap<u32, String>, sum: f64, chosen: Option<fn(i32) -> i32> }

thread_local!(static GAME: RefCell<Game> = RefCell::default());
fn game<T>(f: impl FnOnce(&mut Game) -> T) -> T { GAME.with(|g| f(&mut g.borrow_mut())) }
fn half(x: i32) -> i32 { x / 2 }

#[no_mangle] pub extern "C" fn prepare() {
    game(|g| {
        for i in 0..200_000u32 { g.list.push(i.wrapping_mul(2654435761)); g.sum += (i as f64).sqrt() }
        for i in 0..5000 { g.names.insert(format!("name {i}"), i); g.tree.insert(g.list[i], format!("{i}")); }
        g.chosen = Some(half);
    });
    println!("prepared");
}
#[no_mangle] pub extern "C" fn check_list() -> i64 { game(|g| g.list.iter().fold(0i64, |a, x| a.wrapping_mul(31).wrapping_add(*x as i64))) }
#[no_mangle] pub extern "C" fn check_names() -> i64 { game(|g| (0..5000).map(|i| g.names[&format!("name {i}")] as i64).sum()) }
#[no_mangle] pub extern "C" fn check_tree() -> i64 { game(|g| g.tree.values().fold(0i64, |a, x| a.wrapping_mul(33).wrapping_add(x.len() as i64))) }
#[no_mangle] pub extern "C" fn check_sum() -> f64 { game(|g| g.sum) }
#[no_mangle] pub extern "C" fn check_function() -> i32 { game(|g| g.chosen.map_or(-1, |f| f(100))) }
// What it takes next lies behind what the start took.
#[no_mangle] pub extern "C" fn check_more() -> i32 { let more = vec![7u8; 1 << 20]; let r = check_list(); (r != 0 && more[1 << 19] == 7 && check_list() == r) as i32 }
