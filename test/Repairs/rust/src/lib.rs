// A plugin that repairs each marked method of ../Game.cs, with what wit-bindgen makes of the files that the game writes. mode says how it goes wrong.
wit_bindgen::generate!({
    inline: "
        package test:plugin;
        world plugin {
            import guest:old/old;
            export guest:repairs/repairs;
        }
    ",
    path: ["wit/old.wit", "wit/repairs.wit"],
    generate_all,
});
use exports::guest::repairs::repairs::{Guest, Offer, Rarity};
use guest::old::old;
use std::sync::atomic::{AtomicI32, Ordering};

static MODE: AtomicI32 = AtomicI32::new(0);

#[no_mangle]
pub extern "C" fn mode(m: i32) {
    MODE.store(m, Ordering::Relaxed);
}

struct Plugin;

impl Guest for Plugin {
    fn shop_price(level: i32) -> i32 {
        let (shop, item) = (old::this_shop(), old::shop_price_item());
        match MODE.load(Ordering::Relaxed) {
            1 => unreachable!(),
            2 => loop { std::hint::black_box(level); },
            3 => { old::shop_price(&item, 0); unreachable!() }
            4 => return shop.price(&item, level) + 1000,
            5 => return old::shop_price(&item, level),
            _ => {}
        }
        old::shop_price(&item, level).max(0) + item.worth() + shop.gold()
    }

    fn shop_pay(price: i32) {
        old::this_shop().say(&format!("pays {price}"));
        old::shop_pay(price / 2);
    }

    fn shop_best(_by: String) {
        // 6: it forgets its answer.
        if MODE.load(Ordering::Relaxed) != 6 {
            old::shop_best_give(&old::shop_best_all()[1]);
        }
    }

    fn rules_difficulty(level: i32, before: f64) -> f64 {
        old::rules_difficulty(level, before) / 2.0
    }

    fn rules_offers(most: Option<i32>, names: Vec<String>, rarity: Rarity, is_open: bool) -> Vec<Offer> {
        let was = if rarity == Rarity::Common { old::Rarity::Common } else { old::Rarity::VeryRare };
        let mut all: Vec<Offer> = old::rules_offers(most, &names, was, is_open).into_iter().map(|o| Offer { name: o.name, price: o.price, rarity }).collect();
        all.push(Offer { name: format!("{} VeryRare {is_open}", most.map_or("null".into(), |m| m.to_string())), price: 7, rarity: Rarity::VeryRare });
        all
    }

    fn rules_sum(event: i64, a: Offer, b: Offer, c: Offer, f: f32, bytes: Vec<u8>, r: String) -> i64 {
        event + (a.price + b.price + c.price) as i64 + f as i64 + (bytes.len() + r.len()) as i64 + 1000
    }

    fn rules_start() {
        old::rules_start();
        old::rules_start();
    }
}

export!(Plugin);
