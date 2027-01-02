// Reads answers of the server of Pieces.cs as they come. pieces http://127.0.0.1:PORT. The same source for WASI 0.2 and 0.3.
use wstd::http::body::{Bytes, util::BodyExt, util::combinators::UnsyncBoxBody};
use wstd::http::{Client, Error, Request};
use wstd::prelude::*;
use wstd::time::Duration;

type Body = UnsyncBoxBody<Bytes, Error>;

async fn open(client: &Client, url: &str) -> Result<(u16, Body), Error> {
    let answer = client.send(Request::get(url).body(())?).await?;
    Ok((answer.status().as_u16(), answer.into_body().into_boxed_body()))
}

// The next piece, which is a line here.
async fn next(body: &mut Body) -> String {
    loop {
        match body.frame().await {
            Some(Ok(frame)) => match frame.data_ref() {
                Some(bytes) => return String::from_utf8_lossy(bytes).trim().replace('\n', " "),
                None => continue,
            },
            Some(Err(e)) => return format!("error {}", if format!("{e:?}").contains("Terminated") || format!("{e:?}").contains("error 08") { "terminated" } else if format!("{e:?}").contains("ReadTimeout") || format!("{e:?}").contains("error 10") { "no byte" } else { "?" }),
            None => return "end".into(),
        }
    }
}

#[wstd::main]
async fn main() -> Result<(), Error> {
    let home = std::env::args().nth(1).unwrap();
    let client = Client::new();
    let text = async |path: &str| -> Result<String, Error> { Ok(String::from_utf8(open(&client, &format!("{home}{path}")).await?.1.collect().await?.to_bytes().to_vec())?) };

    // The server sends nothing before the program asks for it, so each of these was there before the next one was sent.
    let (status, mut body) = open(&client, &format!("{home}/steps")).await?;
    println!("the head: {status}");
    for _ in 0..3 {
        text("/go").await?;
        println!("a line: {}", next(&mut body).await);
    }
    println!("then: {}", next(&mut body).await);

    let (_, mut body) = open(&client, &format!("{home}/breaks")).await?;
    println!("breaks: {}", next(&mut body).await);
    text("/go").await?;
    println!("then: {}", next(&mut body).await);

    // Dropped: the server hears that nobody listens, while it sends and while nothing comes.
    for path in ["/endless", "/quiet"] {
        let before = text("/ended").await?;
        let (_, mut body) = open(&client, &format!("{home}{path}")).await?;
        let first = next(&mut body).await;
        let waits = path == "/quiet" && next(&mut body).timeout(Duration::from_millis(100)).await.is_err();
        drop(body);
        let mut ends = false;
        for _ in 0..5 {
            wstd::task::sleep(Duration::from_millis(300)).await;
            ends = text("/ended").await? != before;
            if ends { break }
        }
        println!("{path}: {}{}, and it ends: {ends}", &first[..first.len().min(4)], if waits { ", then nothing" } else { "" });
    }

    let mut hasty = Client::new();
    hasty.set_between_bytes_timeout(Duration::from_millis(100));
    let (_, mut body) = open(&hasty, &format!("{home}/quiet")).await?;
    println!("a time between bytes: {}, {}", next(&mut body).await, next(&mut body).await);

    // A fast server and a program that takes its time. Nothing gets lost.
    let (_, mut body) = open(&client, &format!("{home}/fast")).await?;
    let (mut bytes, mut sum) = (0, 0);
    while let Some(frame) = body.frame().await {
        let frame = frame?;
        let part = frame.data_ref().unwrap();
        bytes += part.len();
        sum += part.iter().map(|b| *b as u64).sum::<u64>();
        wstd::task::sleep(Duration::from_millis(5)).await;
    }
    println!("fast: {bytes} bytes, sum {sum}");
    Ok(())
}
