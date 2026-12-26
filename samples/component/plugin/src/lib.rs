// The plugin in Rust.
wit_bindgen::generate!({ path: "../wit", world: "plugin-with-news", generate_all });

use exports::game::shop::{news, shop};
use game::shop::{downloads::load, host};

struct Plugin;
export!(Plugin);

impl shop::Guest for Plugin {
    fn offers(level: u32) -> Vec<shop::Offer> {
        host::log(&format!("offers for level {level}"));
        let offer = |name: &str, other: u32, tags: &[&str]| shop::Offer {
            name: name.to_string(),
            price: host::price(name).unwrap_or(other),
            tags: tags.iter().map(|tag| tag.to_string()).collect(),
        };
        vec![offer("sword", 10 * level, &["sharp", "new"]), offer("bread", 1, &[])]
    }

    fn buy(name: String, gold: u32) -> shop::Answer {
        match host::price(&name) {
            None => shop::Answer::Refused(format!("no {name} here")),
            Some(price) if price > gold => shop::Answer::Refused("too little gold".to_string()),
            Some(price) => shop::Answer::Sold(gold - price),
        }
    }
}

impl news::Guest for Plugin {
    async fn headlines(addresses: Vec<String>) -> Vec<String> {
        futures::future::join_all(addresses.into_iter().map(async |address| match load(address).await {
            Ok(page) => String::from_utf8_lossy(&page).lines().next().unwrap_or("").to_string(),
            Err(why) => format!("({why})"),
        }))
        .await
    }
}
