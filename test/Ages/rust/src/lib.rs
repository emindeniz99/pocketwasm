// One plugin for an old app and a new one, with what wit-bindgen makes of game.wit, the file of the new app. It asks before it calls what the old one lacks.
wit_bindgen::generate!({ path: "../game.wit", world: "guest" });
use guest::game::game::{self, Hero};

#[no_mangle]
pub extern "C" fn play() {
    if game::has_gift() { game::gift(5) }
    game::log(&format!("{} gold", game::gold()));
    let ada = game::find("Ada");
    if Hero::has_fly() { game::log(&format!("Ada flies to {}", ada.fly(3))) } else { game::log("Ada walks") }
    // The boss is a class that the old app does not know. To ask for what gives it is enough.
    if game::has_boss() {
        let boss = game::boss();
        game::log(&format!("{} has {} left", boss.name(), boss.hit(7)));
    } else { game::log("no boss") }
    if game::has_offers_with_pictures() {
        for one in game::offers_with_pictures() { game::log(&format!("{} at {} with {}", one.name, one.price, one.picture)) }
    } else {
        for one in game::offers() { game::log(&format!("{} at {}", one.name, one.price)) }
    }
    if game::has_sell() {
        for thing in ["sword", "hat"] { game::log(&game::sell(thing).unwrap_or_else(|e| e)) }
    } else { game::log("no market") }
    if game::has_dice() { game::log(&format!("the dice say {}", game::dice("roll"))) } else { game::log("no dice") }
    game::log(&format!("{} has {} gold", ada.name(), game::gold()));
}

// A mistake that the compiler does not see.
#[no_mangle]
pub extern "C" fn careless() { game::gift(1) }
