// The event of the sample as a plugin, and what goes wrong in one.
include!(concat!(env!("SAMPLE"), "/door.rs.txt"));
include!(concat!(env!("SAMPLE"), "/later.rs.txt"));

static mut SAID: String = String::new();

// The address and length of what the last function said.
fn say(what: String) -> i64 {
    unsafe {
        SAID = what;
        let said = &*&raw const SAID;
        (said.as_ptr() as i64) << 32 | said.len() as i64
    }
}

#[no_mangle]
pub extern "C" fn event() -> i64 {
    say(match later() { Ok(()) => "good".into(), Err(e) => e })
}

fn wrong_() -> Vec<String> {
    let player = thing(type_of("Player").unwrap().get("Me").unwrap()).unwrap();
    vec![
        type_of("System.IO.File").map(|_| ()).unwrap_err(),
        player.call("Fails", args![]).map(|_| ()).unwrap_err(),
        player.call("Older", args!["two"]).map(|_| ()).unwrap_err(),
        player.get("Nothing").map(|_| ()).unwrap_err(),
        player.set("Born", &1i64.into()).unwrap_err(),
        format!("{:?}", player.call("Buy", args!["a", 2i64]).unwrap().text),
        format!("{:?}", player.call_all("Turn", args![1i64, &make("UnityEngine.Vector3", args![]).unwrap()]).unwrap()[1].whole),
        format!("{:?}", thing(player.get("Coins").unwrap()).unwrap().items(10).unwrap().iter().map(|v| v.text.clone()).next()),
    ]
}

#[no_mangle]
pub extern "C" fn wrong() -> i64 {
    say(wrong_().join("\n"))
}

// The boss in each frame, and nobody lets go.
#[no_mangle]
pub extern "C" fn frames(n: i32) -> i64 {
    for _ in 0..n {
        std::mem::forget(type_of("Player").unwrap().get("Me").unwrap());
    }
    0
}

#[no_mangle]
pub extern "C" fn waits() -> i64 {
    let player = thing(type_of("Player").unwrap().get("Me").unwrap()).unwrap();
    let up = callback();
    player.call("add_LevelUp", args![&up]).unwrap();
    let task = thing(player.call("Ask", args![]).unwrap()).unwrap();
    let mut said = format!("{:?}", task.wait().unwrap().whole);
    for _ in 0..2 {
        said += &format!(" {:?}", up.wait().unwrap().whole);
    }
    say(said)
}
