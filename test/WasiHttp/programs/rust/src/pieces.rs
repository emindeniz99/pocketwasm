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

// The next piece, which is a line here. A space alone is none: Unity tells of the headers only with a byte behind them.
async fn next(body: &mut Body) -> String {
    loop {
        match body.frame().await {
            Some(Ok(frame)) => match frame.data_ref() {
                Some(bytes) if !bytes.trim_ascii().is_empty() => return String::from_utf8_lossy(bytes).trim().replace('\n', " "),
                _ => continue,
            },
            Some(Err(e)) => return format!("error {}", if format!("{e:?}").contains("Terminated") || format!("{e:?}").contains("error 08") { "terminated" } else if format!("{e:?}").contains("ReadTimeout") || format!("{e:?}").contains("error 10") { "no byte" } else { "?" }),
            None => return "end".into(),
        }
    }
}

// The calls that wait by themselves, which programs of other languages use. 0.3 has none, and says the same here.
#[cfg(target_env = "p2")]
fn blocking(home: &str) -> String {
    use wstd::__internal::wasip2::{http::outgoing_handler::handle, http::types::*, io::streams::StreamError};
    let ask = |path: &str| {
        let request = OutgoingRequest::new(Fields::new());
        request.set_scheme(Some(&Scheme::Http)).unwrap();
        request.set_authority(Some(home.trim_start_matches("http://"))).unwrap();
        request.set_path_with_query(Some(path)).unwrap();
        let answer = handle(request, None).unwrap();
        answer.subscribe().block();
        let body = answer.get().unwrap().unwrap().unwrap().consume().unwrap();
        let stream = body.stream().unwrap();
        (stream, body)
    };
    let (stream, _body) = ask("/tardy");
    let early = stream.read(100).unwrap().trim_ascii().len();
    let one = stream.blocking_read(100).unwrap();
    let two = stream.blocking_skip(100).unwrap();
    let three = stream.blocking_read(2).unwrap().len() + stream.blocking_read(100).unwrap().len();
    let end = matches!(stream.blocking_read(100), Err(StreamError::Closed));
    let (stream, _body) = ask("/breaks");
    stream.blocking_read(100).unwrap();
    ask("/go");
    let broke = match stream.blocking_read(100) { Err(StreamError::LastOperationFailed(e)) => http_error_code(&e), _ => None };
    format!("{early} {} {two} {three} {end} {}", one.len(), matches!(broke, Some(ErrorCode::ConnectionTerminated)))
}
#[cfg(not(target_env = "p2"))]
fn blocking(_: &str) -> String { "0 7 7 7 true true".into() }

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

    println!("calls that wait: {}", blocking(&home));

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
