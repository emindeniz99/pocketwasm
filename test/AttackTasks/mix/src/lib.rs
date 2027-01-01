// A component of honest code, with the allocator and the stack of Rust: whoever comes in at the wrong moment breaks one of them. Mix.cs knows what each function has to give.
#[cfg(not(feature = "busy"))]
wit_bindgen::generate!({ path: "wit", world: "plain", generate_all });
#[cfg(feature = "busy")]
wit_bindgen::generate!({ path: "wit", world: "busy", generate_all });

use exports::t::mix::boxes;
use std::sync::atomic::{AtomicU32, Ordering::Relaxed};
use t::mix::host;

struct Mix;
export!(Mix);

static GONE: AtomicU32 = AtomicU32::new(0);
struct Box_(Vec<String>);
impl Drop for Box_ {
    fn drop(&mut self) { GONE.fetch_add(1, Relaxed); }
}

impl boxes::Guest for Mix {
    type Box = Box_;
    fn gone() -> u32 { GONE.load(Relaxed) }
}
impl boxes::GuestBox for Box_ {
    fn new(a: String) -> Self { Box_(a.chars().map(String::from).collect()) }
    fn text(&self) -> String { self.0.concat() }
}

fn turned(a: &str) -> String { a.chars().rev().collect() }

// Asks for memory of many sizes, and gives it back in another order.
fn work(texts: Vec<String>, n: u32) -> Vec<String> {
    let mut kept: Vec<Vec<u8>> = Vec::new();
    let mut all = Vec::new();
    for (i, text) in texts.into_iter().enumerate() {
        for k in 0..n as usize {
            kept.push(vec![i as u8; (k * 37 + i * 11) % 300 + 1]);
            if k % 3 == 2 { let at = k % kept.len(); let one = kept.swap_remove(at); assert!(one.iter().all(|&x| x == one[0])); }
        }
        all.push(turned(&text));
    }
    assert!(kept.iter().all(|one| one.iter().all(|&x| x == one[0])));
    all
}

fn chat(a: String, n: u32) -> String {
    let door = host::open(n);
    let mut text = a;
    for i in 0..n { let more = format!("{i}"); text = host::ask(&text, i) + &more; }
    format!("{text}/{}", door.number())
}

#[cfg(not(feature = "busy"))]
impl Guest for Mix {
    fn work(texts: Vec<String>, n: u32) -> Vec<String> { work(texts, n) }
    fn chat(a: String, n: u32) -> String { chat(a, n) }
}

#[cfg(feature = "busy")]
impl Guest for Mix {
    fn work(texts: Vec<String>, n: u32) -> Vec<String> { work(texts, n) }
    fn chat(a: String, n: u32) -> String { chat(a, n) }

    // Even: one question after the other. Odd: all at a time, and one more that nobody waits for.
    async fn talk(a: String, n: u32) -> String {
        use t::mix::slow::later;
        if n % 2 == 0 {
            let mut text = a;
            for i in 0..n { text = later(text, i).await; }
            return text;
        }
        let all = futures::future::join_all((0..n).map(|i| later(format!("{a}{i}"), i)));
        let mut never = std::pin::pin!(later(a.clone(), 1000));
        let _ = futures::poll!(never.as_mut());
        all.await.join("|")
    }

    async fn pass(mut s: wit_bindgen::StreamReader<u8>) -> wit_bindgen::StreamReader<u8> {
        let (mut tx, rx) = wit_stream::new();
        wit_bindgen::spawn_local(async move {
            loop {
                let (how, bytes) = s.read(Vec::with_capacity(97)).await;
                let ends = !matches!(how, wit_bindgen::StreamResult::Complete(_));
                let left = tx.write_all(bytes.iter().map(|x| x ^ 0x5A).collect()).await;
                if ends || !left.is_empty() { break; }
            }
        });
        rx
    }

    async fn words(mut s: wit_bindgen::StreamReader<String>) -> wit_bindgen::StreamReader<String> {
        let (mut tx, rx) = wit_stream::new();
        wit_bindgen::spawn_local(async move {
            while let Some(one) = s.next().await {
                if tx.write_one(turned(&one)).await.is_some() { break; }
            }
        });
        rx
    }

    async fn soon(s: wit_bindgen::FutureReader<String>, n: u32) -> String {
        let text = t::mix::slow::later(format!("{n}"), n).await;
        s.await + &text
    }
}
