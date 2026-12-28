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
        player.call("Fails", vec![]).map(|_| ()).unwrap_err(),
        player.set("Level", text("two")).unwrap_err(),
        player.get("Nothing").map(|_| ()).unwrap_err(),
        player.set("Born", number(1.0)).unwrap_err(),
    ]
}

#[no_mangle]
pub extern "C" fn wrong() -> i64 {
    say(wrong_().join("\n"))
}
