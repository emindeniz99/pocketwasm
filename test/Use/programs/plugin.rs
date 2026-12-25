// A plugin as a game could load it: no main, functions for C# and one of C#. rustc --target wasm32-unknown-unknown --crate-type cdylib
#[link(wasm_import_module = "game")]
extern "C" { fn say(text: *const u8, length: usize); fn random(below: i32) -> i32; }

static mut SCORES: Vec<(String, i32)> = Vec::new();

#[no_mangle]
pub extern "C" fn room(length: usize) -> *mut u8 { let mut v = Vec::with_capacity(length); let p = v.as_mut_ptr(); std::mem::forget(v); p }

#[no_mangle]
#[allow(static_mut_refs)]
pub unsafe extern "C" fn score(name: *mut u8, length: usize, points: i32) -> i32 {
    let name = String::from_utf8(Vec::from_raw_parts(name, length, length)).unwrap();
    SCORES.push((name, points + random(10)));
    SCORES.sort_by_key(|s| -s.1);
    let text = SCORES.iter().map(|s| format!("{} {}", s.0, s.1)).collect::<Vec<_>>().join(", ");
    say(text.as_ptr(), text.len());
    SCORES.len() as i32
}

#[no_mangle]
pub extern "C" fn mean(a: f32, b: f64) -> f64 { (a as f64 + b) / 2.0 }
