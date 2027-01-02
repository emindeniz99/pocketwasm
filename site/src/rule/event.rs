static PRICE: AtomicI32 = AtomicI32::new(0);

impl Guest for Event {
    fn on_event() {
        // Few coins? Pay less.
        let price = if garden::coins() < 1000 { 60 } else { 120 };
        PRICE.store(price, Relaxed);
        let offer = windows::open("offer", false);
        windows::fill(offer,
            &texts(["title", "picture", "count", "text", "time", "buy"]),
            &texts(["Spring flowers", "tulip", "×3", "3 tulips for you", "Today", &price.to_string()]));
    }

    fn on_window(_window: i32, part: String) {
        if part == "buy" && garden::pay(PRICE.load(Relaxed)) {
            garden::give("tulip", 3);
        }
    }
}
