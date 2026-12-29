//! Makes a module that needs only WebAssembly 2.0 without SIMD of one that uses more. README.md has the rest.
//! As a module itself it wants nothing from outside: room(LENGTH) says where the file goes, lower(LENGTH, PAGES, HOW, NAME) leaves six numbers, the place and length of the new module, of its map, which is empty for a module that comes out as it was, and of the names that it imports from, with a line for each, and after a trap said() leaves two, those of the reason. needs() in place of lower leaves two: what the file asks of an app.
mod body;
mod module;
mod plan;
pub mod switching;

pub use module::{Options, PARTS, asks, lower, needs};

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

    /// how: 1 for -hide, 2 for -memory, and from 4 on a bit for each of PARTS that the app has.
    /// The name of the old module for the map is in the file behind it, so many bytes. 0: no map.
    #[unsafe(no_mangle)]
    extern "C" fn lower(length: usize, pages: u32, how: u32, name: usize) -> *const usize {
        let all = std::mem::take(&mut *FILE.lock().unwrap());
        if length.checked_add(name) != Some(all.len()) || pages > 32768 || how >> 2 >= 1 << PARTS.len() { fail("the numbers do not fit the file") }
        let made = super::lower(&all[..length], &Options { room: pages as u64, hide: how & 1 != 0, memory: how & 2 != 0, has: PARTS.iter().enumerate().filter(|(i, _)| how >> (i + 2) & 1 != 0).map(|x| x.1.1).collect() });
        let map = if name > 0 && !made.places.is_empty() { source_map(&String::from_utf8_lossy(&all[length..]), &made.places) } else { String::new() };
        let (asks, wasm, map) = (asks(&made.wasm).join("\n").leak(), made.wasm.leak(), map.leak());
        numbers([wasm.as_ptr() as usize, wasm.len(), map.as_ptr() as usize, map.len(), asks.as_ptr() as usize, asks.len()])
    }

    /// The place and length of what needs() says of the file.
    #[unsafe(no_mangle)]
    extern "C" fn needs() -> *const usize {
        let said = super::needs(&std::mem::take(&mut *FILE.lock().unwrap())).leak();
        numbers([said.as_ptr() as usize, said.len()])
    }

    #[unsafe(no_mangle)]
    extern "C" fn said() -> *const usize {
        let said = SAID.lock().unwrap().clone().leak();
        numbers([said.as_ptr() as usize, said.len()])
    }
}

/// Memory for one run. Rust's own allocator looks for the best place, and that was 13 % of the time here. This one has a list of free blocks for each power of two and gives none back: the game throws the whole instance away.
#[cfg(target_arch = "wasm32")]
mod room {
    use std::alloc::{GlobalAlloc, Layout};
    use std::cell::UnsafeCell;

    struct Lists(UnsafeCell<([usize; 32], usize, usize)>); // the first free block of each size, where a new one goes, and the end
    // A module has one thread.
    unsafe impl Sync for Lists {}
    #[global_allocator]
    static LISTS: Lists = Lists(UnsafeCell::new(([0; 32], 0, 0)));

    /// The power of two that has room, from 8 on.
    fn class(l: &Layout) -> usize { 32 - ((l.size().max(l.align()).max(8) - 1) as u32).leading_zeros() as usize }

    unsafe impl GlobalAlloc for Lists {
        unsafe fn alloc(&self, l: Layout) -> *mut u8 {
            let c = class(&l);
            if c > 31 { return std::ptr::null_mut() }
            unsafe {
                let (lists, next, end) = &mut *self.0.get();
                let free = lists[c];
                if free != 0 {
                    lists[c] = *(free as *const usize);
                    return free as *mut u8
                }
                let align = l.align().max(8);
                let mut at = (*next + align - 1) & !(align - 1);
                if at + (1 << c) > *end || *end == 0 {
                    let pages = ((1usize << c) + align >> 16) + 16;
                    let was = core::arch::wasm32::memory_grow(0, pages);
                    if was == usize::MAX { return std::ptr::null_mut() }
                    if was << 16 != *end { at = was << 16 }
                    *end = (was + pages) << 16;
                }
                *next = at + (1 << c);
                at as *mut u8
            }
        }
        unsafe fn dealloc(&self, p: *mut u8, l: Layout) {
            let c = class(&l);
            unsafe {
                let (lists, ..) = &mut *self.0.get();
                *(p as *mut usize) = lists[c];
                lists[c] = p as usize
            }
        }
        unsafe fn realloc(&self, p: *mut u8, l: Layout, n: usize) -> *mut u8 {
            unsafe {
                let to = Layout::from_size_align_unchecked(n, l.align());
                if class(&l) == class(&to) { return p }
                let q = self.alloc(to);
                if !q.is_null() {
                    std::ptr::copy_nonoverlapping(p, q, l.size().min(n));
                    self.dealloc(p, l)
                }
                q
            }
        }
    }
}
