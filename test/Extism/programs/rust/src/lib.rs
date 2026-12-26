// The plugin that each kit of Extism makes in its own language: greet uses the configuration, the log and a function of the game, add keeps a sum between two calls, fail reports an error, words does some work.
use extism_pdk::*;
use std::collections::HashMap;

#[host_fn("extism:host/user")]
extern "ExtismHost" {
    fn player(name: String) -> String;
}

#[plugin_fn]
pub fn greet(name: String) -> FnResult<String> {
    info!("greet {}", name);
    let word = config::get("greeting")?.unwrap_or("Hello".to_string());
    Ok(format!("{word}, {}!", unsafe { player(name)? }))
}

#[plugin_fn]
pub fn add(points: String) -> FnResult<String> {
    let sum: i64 = var::get::<String>("sum")?.unwrap_or("0".to_string()).parse::<i64>()? + points.parse::<i64>()?;
    var::set("sum", sum.to_string())?;
    Ok(sum.to_string())
}

#[plugin_fn]
pub fn fail(text: String) -> FnResult<String> {
    Err(WithReturnCode::new(Error::msg(format!("no number: {text}")), 3))
}

#[plugin_fn]
pub fn words(text: String) -> FnResult<String> {
    let mut counts: HashMap<&str, i32> = HashMap::new();
    for word in text.split(' ') {
        *counts.entry(word).or_insert(0) += 1;
    }
    let mut all: Vec<_> = counts.into_iter().collect();
    all.sort_by(|a, b| b.1.cmp(&a.1).then(a.0.cmp(b.0)));
    Ok(all.iter().map(|(word, count)| format!("{word} {count}")).collect::<Vec<_>>().join("\n"))
}
