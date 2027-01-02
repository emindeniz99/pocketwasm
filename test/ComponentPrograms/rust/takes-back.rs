// A program for WASI 0.3 that takes back what it wrote, and then writes and goes in one go. What reads its output finds bytes and the end at once. For 0.2, which has no such thing, it only says the same.

#[cfg(target_env = "p3")]
fn says() {
    #[link(wasm_import_module = "wasi:cli/stdout@0.3.0")]
    unsafe extern "C" {
        #[link_name = "[stream-new-0]write-via-stream"]
        fn new() -> u64;
        #[link_name = "write-via-stream"]
        fn give(reads: u32) -> u32;
        #[link_name = "[async-lower][stream-write-0]write-via-stream"]
        fn write(writes: u32, from: *const u8, count: usize) -> i32;
        #[link_name = "[stream-cancel-write-0]write-via-stream"]
        fn take_back(writes: u32) -> i32;
        #[link_name = "[stream-drop-writable-0]write-via-stream"]
        fn leave(writes: u32);
    }
    let rest = || std::thread::sleep(std::time::Duration::from_millis(5));
    unsafe {
        let both = new();
        let writes = (both >> 32) as u32;
        give(both as u32);
        rest();
        assert_eq!(write(writes, b"never\n".as_ptr(), 6), -1);
        assert_eq!(take_back(writes), 2);
        rest();
        assert_eq!(write(writes, b"written\n".as_ptr(), 8), 8 << 4);
        leave(writes);
    }
    rest();
}

#[cfg(not(target_env = "p3"))]
fn says() {
    println!("written");
}

fn main() {
    says();
    println!("end");
}
