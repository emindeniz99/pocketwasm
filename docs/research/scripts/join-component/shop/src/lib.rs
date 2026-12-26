// The shop of samples/component without its part that waits, and with something for WASI: it reads a file and prints.
wit_bindgen::generate!({ path: "../../../../../samples/component/wit", world: "plugin", generate_all });

use exports::game::shop::shop;
use game::shop::host;

struct Plugin;
export!(Plugin);

impl shop::Guest for Plugin {
    fn offers(level: u32) -> Vec<shop::Offer> {
        host::log(&format!("offers for level {level}"));
        // name, price, tags with commas between
        let list = std::fs::read_to_string("/offers.txt").unwrap_or_else(|why| panic!("{why}"));
        println!("read {} bytes", list.len());
        list.lines()
            .map(|line| {
                let mut parts = line.split(';');
                let name = parts.next().unwrap_or("").to_string();
                let price = parts.next().and_then(|price| price.parse::<u32>().ok()).unwrap_or(1);
                let price = host::price(&name).unwrap_or(price * level);
                shop::Offer { name, price, tags: parts.map(|tag| tag.to_string()).collect() }
            })
            .collect()
    }

    fn buy(name: String, gold: u32) -> shop::Answer {
        match host::price(&name) {
            None => shop::Answer::Refused(format!("no {name} here")),
            Some(price) if price > gold => shop::Answer::Refused("too little gold".to_string()),
            Some(price) => shop::Answer::Sold(gold - price),
        }
    }
}
