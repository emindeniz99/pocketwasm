//! The function "work" of ../run/plugin.c as somebody writes it in Rust, with heroes that it holds while it waits.
//! WIT: the folder with game.wit, which run.sh writes.
wit_bindgen::generate!({ path: "wit", world: "guest" });
use guest::game::game;
use std::collections::BTreeMap;

fn mix(h: u32, bytes: &[u8]) -> u32 {
    bytes.iter().fold(h, |h, b| (h ^ *b as u32).wrapping_mul(16777619))
}

#[no_mangle]
pub extern "C" fn work(id: i32, steps: i32, ends: i32) -> u32 {
    let mut h = 2166136261u32.wrapping_add(id as u32);
    let mut all: BTreeMap<String, (String, game::Hero)> = BTreeMap::new();
    for i in 0..steps {
        let on_stack: [u8; 300] = core::array::from_fn(|k| (id * 7 + i + k as i32) as u8);
        let answer = game::ask(&format!("{id}:{i}:{h}"));
        let hero = game::make();
        hero.set_name(&answer);
        all.insert(format!("{}", h % 1000), (answer, hero));
        for (key, (text, hero)) in &all {
            h = mix(mix(h, key.as_bytes()), text.as_bytes());
            h = mix(h, hero.name().as_bytes()).wrapping_add(hero.heal(i) as u32);
        }
        h = mix(h, &on_stack);
        if i == ends {
            drop(all);
            panic!("ends");
        }
        if let Err(e) = game::try_(&format!("{id}?{i}")) {
            h = mix(h, e.as_bytes());
        }
        if i % 3 == 1 {
            all.pop_first();
        }
    }
    game::say(&format!("{id} ends {h}"));
    h
}
