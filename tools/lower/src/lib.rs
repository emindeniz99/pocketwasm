//! Makes a module that needs only WebAssembly 2.0 without SIMD of one that uses more. README.md has the rest.
//! As a module itself it wants nothing from outside: room(LENGTH) says where the file goes, lower(LENGTH, PAGES, HIDE, NAME) leaves four numbers, the place and length of the new module and of its map, which is empty for a module that comes out as it was, and after a trap said() leaves two, those of the reason.
mod body;
mod module;
mod plan;

pub use module::{Options, lower};

/// A source map whose source is the old module: like all maps of WebAssembly it has one line, and a column is a place in the file.
pub fn source_map(from: &str, places: &[(u64, u64)]) -> String {
    const DIGITS: &[u8] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    let mut s = String::new();
    let mut number = |x: i64| {
        let mut x = if x < 0 { (-x) << 1 | 1 } else { x << 1 };
        loop { let more = x > 31; s.push(DIGITS[(x & 31) as usize | (more as usize) << 5] as char); x >>= 5; if !more { break } }
        s.len()
    };
    let (mut column, mut old) = (0, 0);
    let mut ends = vec![];
    for &(a, b) in places { number(a as i64 - column); number(0); number(0); ends.push(number(b as i64 - old)); (column, old) = (a as i64, b as i64) }
    let mut mappings = String::with_capacity(s.len() + ends.len());
    let mut at = 0;
    for e in ends { if at > 0 { mappings.push(',') } mappings.push_str(&s[at..e]); at = e }
    let name: String = std::path::Path::new(from).file_name().map(|n| n.to_string_lossy()).unwrap_or_default().chars().filter(|c| *c != '"' && *c != '\\' && *c >= ' ').collect();
    format!("{{\"version\":3,\"sources\":[\"{name}\"],\"names\":[],\"mappings\":\"{mappings}\"}}")
}

#[cfg(not(target_arch = "wasm32"))]
pub fn fail(text: &str) -> ! { eprintln!("lower: {text}"); std::process::exit(1) }

#[cfg(target_arch = "wasm32")]
pub use exports::fail;

#[cfg(target_arch = "wasm32")]
mod exports {
    use super::*;
    use std::sync::Mutex;

    // One call for each instance, so nothing here is ever given back.
    static FILE: Mutex<Vec<u8>> = Mutex::new(vec![]);
    static SAID: Mutex<String> = Mutex::new(String::new());

    pub fn fail(text: &str) -> ! {
        if let Ok(mut said) = SAID.lock() { *said = text.to_string() }
        core::arch::wasm32::unreachable()
    }

    fn numbers<const N: usize>(x: [usize; N]) -> *const usize { Box::leak(Box::new(x)).as_ptr() }

    #[unsafe(no_mangle)]
    extern "C" fn room(length: usize) -> *mut u8 {
        let mut file = FILE.lock().unwrap();
        *file = vec![0; length];
        file.as_mut_ptr()
    }

    /// The name of the old module for the map is in the file behind it, so many bytes. 0: no map.
    #[unsafe(no_mangle)]
    extern "C" fn lower(length: usize, pages: u32, hide: bool, name: usize) -> *const usize {
        let all = std::mem::take(&mut *FILE.lock().unwrap());
        if length.checked_add(name) != Some(all.len()) || pages > 32768 { fail("the numbers do not fit the file") }
        let made = super::lower(&all[..length], &Options { room: pages as u64, hide });
        let map = if name > 0 && !made.places.is_empty() { source_map(&String::from_utf8_lossy(&all[length..]), &made.places) } else { String::new() };
        let (wasm, map) = (made.wasm.leak(), map.leak());
        numbers([wasm.as_ptr() as usize, wasm.len(), map.as_ptr() as usize, map.len()])
    }

    #[unsafe(no_mangle)]
    extern "C" fn said() -> *const usize {
        let said = SAID.lock().unwrap().clone().leak();
        numbers([said.as_ptr() as usize, said.len()])
    }
}
