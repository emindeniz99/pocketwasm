// The same idea as shop.js and shop.lua, as a plugin. wit-bindgen makes the functions from game.wit, which the class Game made.
wit_bindgen::generate!({ path: "../game.wit", world: "guest" });
use guest::game::game;

#[no_mangle]
pub extern "C" fn shop() {
    let rarities = ["common", "rare", "epic"];
    for offer in game::offers() {
        match game::pay(offer.price) {
            Ok(()) => game::log(&format!("bought {} ({}), {} gold left", offer.name, rarities[offer.rarity as usize], game::gold())),
            Err(e) => game::log(&format!("no {}: {e}", offer.name)),
        }
    }
    let hero = game::find("Ada").unwrap();
    // The plugin stands still here until the player has answered.
    if game::ask(&format!("{} has {} points. Heal?", hero.name(), hero.hp()), &["yes".into(), "no".into()]) == Some(0) {
        game::log(&format!("{} has {} points now", hero.name(), hero.heal(50)));
    }
}
