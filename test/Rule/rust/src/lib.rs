// What stands around event.rs, the text of the website: the functions of the game out of wit, which run.sh puts beside this, and a word for a list of texts.
use std::sync::atomic::{AtomicI32, Ordering::Relaxed};
wit_bindgen::generate!({ path: "wit", world: "plugin", generate_all });
use exports::guest::event::event::Guest;
use guest::{garden::garden, windows::windows};

struct Event;
export!(Event);

fn texts<const N: usize>(all: [&str; N]) -> [String; N] {
    all.map(String::from)
}

include!("../event.rs");
