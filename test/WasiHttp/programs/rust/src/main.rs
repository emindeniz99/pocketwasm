// Asks the server of Program.cs over wasi:http, with the crate wstd. asks http://127.0.0.1:PORT http://127.0.0.1:OTHER. The same source for WASI 0.2 and 0.3.
use anyhow::Result;
use wstd::http::{Body, Client, Method, Request};
use wstd::prelude::*;
use wstd::time::{Duration, Instant};

async fn ask(client: &Client, method: Method, url: String, headers: &[(&str, &str)], body: Vec<u8>) -> Result<String> {
    let mut request = Request::builder().method(method).uri(url);
    for (name, value) in headers {
        request = request.header(*name, value.as_bytes());
    }
    let response = client.send(request.body(Body::from(body))?).await?;
    let status = response.status().as_u16();
    let mut all: Vec<_> = response.headers().iter().filter(|(name, _)| name.as_str().starts_with("x-")).map(|(name, value)| format!("{name}={}", String::from_utf8_lossy(value.as_bytes()))).collect();
    all.sort();
    let mut body = response.into_body();
    let bytes = body.contents().await?;
    let text = if bytes.len() > 100 { format!("{} bytes, sum {}", bytes.len(), bytes.iter().map(|b| *b as u64).sum::<u64>()) } else { String::from_utf8_lossy(bytes).into_owned() };
    Ok(format!("{status} [{}] {text}", all.join(" ")))
}

fn show(what: &str, r: Result<String>) {
    match r {
        Ok(text) => println!("{what}: {text}"),
        Err(e) => println!("{what}: error {}", format!("{e:?}").split(['\n', '(', ' ']).next().unwrap_or("")),
    }
}

#[wstd::main]
async fn main() -> Result<()> {
    let args: Vec<String> = std::env::args().collect();
    let (home, other) = (&args[1], &args[2]);
    let client = Client::new();
    let get = |path: &str| ask(&client, Method::GET, format!("{home}{path}"), &[], vec![]);
    show("get", get("/scores?level=3").await);
    show("post", ask(&client, Method::POST, format!("{home}/echo"), &[("x-key", "u 1"), ("content-type", "text/plain")], "Grüße".into()).await);
    show("letters in a header", ask(&client, Method::POST, format!("{home}/echo"), &[("x-key", "ü 1")], vec![]).await);
    show("missing", get("/nothing").await);
    show("large", get("/large/300000").await);
    show("too large", get("/large/2000000").await);
    show("sent too much", ask(&client, Method::POST, format!("{home}/echo"), &[], vec![7; 20000]).await);
    show("moved", get("/moved").await);
    show("another server", ask(&client, Method::GET, format!("{other}/scores"), &[], vec![]).await);
    show("a user in front", ask(&client, Method::GET, format!("{}/scores", home.replace("//", "//me@")), &[], vec![]).await);

    // Two at once take as long as one.
    let start = Instant::now();
    let (a, b) = futures_lite_zip(get("/slow/300"), get("/slow/300")).await;
    let took = Instant::now().duration_since(start);
    show("slow", a);
    show("slow too", b);
    println!("at once: {}", took < Duration::from_millis(550) && took >= Duration::from_millis(290));

    let mut hasty = Client::new();
    hasty.set_first_byte_timeout(Duration::from_millis(100));
    show("hasty", ask(&hasty, Method::GET, format!("{home}/slow/2000"), &[], vec![]).await);
    // And with the program's own clock: the request is given up in the middle.
    let given_up = get("/slow/2000").timeout(Duration::from_millis(100)).await;
    println!("given up: {}", given_up.is_err());
    show("after that", get("/scores").await);
    Ok(())
}

async fn futures_lite_zip<A, B>(a: impl std::future::Future<Output = A>, b: impl std::future::Future<Output = B>) -> (A, B) {
    use std::future::poll_fn;
    use std::pin::pin;
    use std::task::Poll;
    let (mut a, mut b) = (pin!(a), pin!(b));
    let (mut one, mut two) = (None, None);
    poll_fn(|c| {
        if one.is_none() {
            if let Poll::Ready(x) = a.as_mut().poll(c) {
                one = Some(x);
            }
        }
        if two.is_none() {
            if let Poll::Ready(x) = b.as_mut().poll(c) {
                two = Some(x);
            }
        }
        if one.is_some() && two.is_some() { Poll::Ready(()) } else { Poll::Pending }
    })
    .await;
    (one.unwrap(), two.unwrap())
}
