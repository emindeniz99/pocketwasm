wit_bindgen::generate!({ path: "wit", world: "tool" });
use exports::test::tools::shop::{Guest, Offer};

struct Tool;
impl Guest for Tool {
    fn offers(items: Vec<String>) -> Result<Vec<Offer>, String> {
        if items.iter().any(|x| x.is_empty()) {
            return Err("an item without a name".into());
        }
        Ok(items.into_iter().filter_map(|name| test::tools::host::price(&name).map(|price| Offer { name, price })).collect())
    }
}
export!(Tool);
