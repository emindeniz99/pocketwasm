// The guests of Formats.cs that use the library that their format has for Rust, one for each feature.
// All of them read every field that they get: the sum of what they saw goes back to C#, which compares it.
use std::ptr::addr_of_mut;

mod game {
    #[link(wasm_import_module = "game")]
    extern "C" {
        pub fn call(function: i32, from: *const u8, length: usize, to: *mut u8, room: usize) -> usize;
    }
}

#[repr(align(8))]
struct Room(#[allow(dead_code)] [u8; 4096]);
static mut ROOM: Room = Room([0; 4096]);

fn call(function: i32, bytes: &[u8]) -> &'static [u8] {
    unsafe {
        let room = addr_of_mut!(ROOM) as *mut u8;
        let length = game::call(function, bytes.as_ptr(), bytes.len(), room, 4096);
        std::slice::from_raw_parts(room, length)
    }
}

fn see(name: &str, price: i32, weight: f64) -> f64 {
    (name.len() + name.as_bytes()[0] as usize) as f64 + price as f64 + weight
}

#[no_mangle]
pub extern "C" fn empty(n: i32) -> f64 {
    let mut x = 0.0;
    for i in 0..n {
        x = std::hint::black_box(i as f64);
    }
    x
}

fn times(n: i32, one: impl Fn(i32) -> f64) -> f64 {
    let mut sum = 0.0;
    for i in 0..n {
        sum += one(i);
    }
    sum
}

#[cfg(any(feature = "json", feature = "messagepack", feature = "cbor"))]
mod format {
    use super::*;
    #[allow(unused_imports)]
    use serde::{Deserialize, Serialize};

    // The names of the fields travel with each record. A name that this guest does not know is no error, and one that is missing has its default.
    #[derive(Serialize, Deserialize, Default)]
    #[serde(default)]
    pub struct Row<'a> {
        #[cfg_attr(not(feature = "cbor"), serde(borrow))]
        pub name: std::borrow::Cow<'a, str>,
        pub price: i32,
        pub weight: f64,
    }

    #[cfg(feature = "json")]
    pub fn give<T: Serialize>(x: &T, out: &mut Vec<u8>) {
        serde_json::to_writer(out, x).unwrap()
    }
    #[cfg(feature = "json")]
    pub fn take<T: Deserialize<'static>>(from: &'static [u8]) -> T {
        serde_json::from_slice(from).unwrap()
    }
    #[cfg(feature = "messagepack")]
    pub fn give<T: Serialize>(x: &T, out: &mut Vec<u8>) {
        x.serialize(&mut rmp_serde::Serializer::new(out).with_struct_map()).unwrap()
    }
    #[cfg(feature = "messagepack")]
    pub fn take<T: Deserialize<'static>>(from: &'static [u8]) -> T {
        rmp_serde::from_slice(from).unwrap()
    }
    #[cfg(feature = "cbor")]
    pub fn give<T: Serialize>(x: &T, out: &mut Vec<u8>) {
        ciborium::into_writer(x, out).unwrap()
    }
    #[cfg(feature = "cbor")]
    pub fn take<T: serde::de::DeserializeOwned>(from: &'static [u8]) -> T {
        ciborium::from_reader(from).unwrap()
    }

    pub fn add(a: f64, b: f64, out: &mut Vec<u8>) -> f64 {
        give(&(a, b), out);
        take(call(0, out))
    }
    pub fn say(text: &str, out: &mut Vec<u8>) -> f64 {
        give(&text, out);
        let s: String = take(call(1, out));
        (s.len() + s.as_bytes()[0] as usize) as f64
    }
    pub fn rows(_: &mut Vec<u8>) -> f64 {
        let rows: Vec<Row> = take(call(2, &[]));
        rows.iter().map(|r| see(&r.name, r.price, r.weight)).sum()
    }
    pub fn count(out: &mut Vec<u8>) -> f64 {
        let ten: [Row; 10] = std::array::from_fn(|k| Row { name: "hello w".into(), price: k as i32 * 100, weight: k as f64 + 0.5 });
        give(&ten, out);
        take::<i32>(call(3, out)) as f64
    }
}

#[cfg(feature = "protobuf")]
mod format {
    use super::*;
    use prost::Message;

    #[derive(Clone, PartialEq, Message)]
    pub struct Two {
        #[prost(double, tag = "1")]
        pub a: f64,
        #[prost(double, tag = "2")]
        pub b: f64,
    }
    #[derive(Clone, PartialEq, Message)]
    pub struct Text {
        #[prost(string, tag = "1")]
        pub text: String,
    }
    #[derive(Clone, PartialEq, Message)]
    pub struct Row {
        #[prost(string, tag = "1")]
        pub name: String,
        #[prost(int32, tag = "2")]
        pub price: i32,
        #[prost(double, tag = "3")]
        pub weight: f64,
    }
    #[derive(Clone, PartialEq, Message)]
    pub struct Rows {
        #[prost(message, repeated, tag = "1")]
        pub rows: Vec<Row>,
    }
    #[derive(Clone, PartialEq, Message)]
    pub struct Count {
        #[prost(int32, tag = "1")]
        pub count: i32,
    }

    pub fn add(a: f64, b: f64, out: &mut Vec<u8>) -> f64 {
        Two { a, b }.encode(out).unwrap();
        Two::decode(call(0, out)).unwrap().a
    }
    pub fn say(text: &str, out: &mut Vec<u8>) -> f64 {
        Text { text: text.into() }.encode(out).unwrap();
        let s = Text::decode(call(1, out)).unwrap().text;
        (s.len() + s.as_bytes()[0] as usize) as f64
    }
    pub fn rows(_: &mut Vec<u8>) -> f64 {
        let rows = Rows::decode(call(2, &[])).unwrap().rows;
        rows.iter().map(|r| see(&r.name, r.price, r.weight)).sum()
    }
    pub fn count(out: &mut Vec<u8>) -> f64 {
        let rows = (0..10).map(|k| Row { name: "hello w".into(), price: k * 100, weight: k as f64 + 0.5 }).collect();
        Rows { rows }.encode(out).unwrap();
        Count::decode(call(3, out)).unwrap().count as f64
    }
}

// As flatc writes it, by hand: a table with its fields, checked before the first read as root() does it.
#[cfg(feature = "flatbuffers")]
mod format {
    use super::*;
    use flatbuffers::{FlatBufferBuilder, Follow, ForwardsUOffset, InvalidFlatbuffer, Table, Vector, Verifiable, Verifier};

    macro_rules! table {
        ($name:ident { $($field:ident: $type:ty = $at:expr),* }) => {
            #[derive(Copy, Clone)]
            pub struct $name<'a>(Table<'a>);
            impl<'a> Follow<'a> for $name<'a> {
                type Inner = $name<'a>;
                unsafe fn follow(buf: &'a [u8], loc: usize) -> Self { $name(Table::new(buf, loc)) }
            }
            impl Verifiable for $name<'_> {
                fn run_verifier(v: &mut Verifier, pos: usize) -> Result<(), InvalidFlatbuffer> {
                    v.visit_table(pos)?$(.visit_field::<$type>(stringify!($field), $at, false)?)*.finish();
                    Ok(())
                }
            }
        };
    }
    table!(Two { a: f64 = 4, b: f64 = 6 });
    table!(Text { text: ForwardsUOffset<&str> = 4 });
    table!(Row { name: ForwardsUOffset<&str> = 4, price: i32 = 6, weight: f64 = 8 });
    table!(Rows { rows: ForwardsUOffset<Vector<'_, ForwardsUOffset<Row<'_>>>> = 4 });
    table!(Count { count: i32 = 4 });

    // The bytes come from the game itself, so a guest can leave the check away.
    #[cfg(feature = "unchecked")]
    macro_rules! root {
        ($type:ident, $from:expr) => {
            unsafe { flatbuffers::root_unchecked::<$type>($from) }
        };
    }
    #[cfg(not(feature = "unchecked"))]
    macro_rules! root {
        ($type:ident, $from:expr) => {
            flatbuffers::root::<$type>($from).unwrap()
        };
    }

    thread_local!(static BUILDER: std::cell::RefCell<FlatBufferBuilder<'static>> = std::cell::RefCell::new(FlatBufferBuilder::with_capacity(4096)));

    fn send(function: i32, write: impl FnOnce(&mut FlatBufferBuilder<'static>)) -> &'static [u8] {
        BUILDER.with(|b| {
            let mut b = b.borrow_mut();
            b.reset();
            write(&mut b);
            call(function, b.finished_data())
        })
    }

    pub fn add(a: f64, b: f64, _: &mut Vec<u8>) -> f64 {
        let r = send(0, |f| {
            let t = f.start_table();
            f.push_slot::<f64>(6, b, 0.0);
            f.push_slot::<f64>(4, a, 0.0);
            let t = f.end_table(t);
            f.finish_minimal(t);
        });
        let r = root!(Two, r);
        unsafe { r.0.get::<f64>(4, Some(0.0)).unwrap() }
    }
    pub fn say(text: &str, _: &mut Vec<u8>) -> f64 {
        let r = send(1, |f| {
            let s = f.create_string(text);
            let t = f.start_table();
            f.push_slot_always(4, s);
            let t = f.end_table(t);
            f.finish_minimal(t);
        });
        let r = root!(Text, r);
        let s = unsafe { r.0.get::<ForwardsUOffset<&str>>(4, None).unwrap() };
        (s.len() + s.as_bytes()[0] as usize) as f64
    }
    pub fn rows(_: &mut Vec<u8>) -> f64 {
        let r = root!(Rows, call(2, &[]));
        let rows = unsafe { r.0.get::<ForwardsUOffset<Vector<ForwardsUOffset<Row>>>>(4, None).unwrap() };
        rows.iter()
            .map(|r| unsafe { see(r.0.get::<ForwardsUOffset<&str>>(4, None).unwrap(), r.0.get::<i32>(6, Some(0)).unwrap(), r.0.get::<f64>(8, Some(0.0)).unwrap()) })
            .sum()
    }
    pub fn count(_: &mut Vec<u8>) -> f64 {
        let r = send(3, |f| {
            let ten: [_; 10] = std::array::from_fn(|k| {
                let name = f.create_string("hello w");
                let t = f.start_table();
                f.push_slot::<f64>(8, k as f64 + 0.5, 0.0);
                f.push_slot_always(4, name);
                f.push_slot::<i32>(6, k as i32 * 100, 0);
                f.end_table(t)
            });
            let v = f.create_vector(&ten);
            let t = f.start_table();
            f.push_slot_always(4, v);
            let t = f.end_table(t);
            f.finish_minimal(t);
        });
        let r = root!(Count, r);
        unsafe { r.0.get::<i32>(4, Some(0)).unwrap() as f64 }
    }
}

macro_rules! export {
    ($name:ident, $i:ident, $out:ident, $one:expr) => {
        #[no_mangle]
        pub extern "C" fn $name(n: i32) -> f64 {
            let out = std::cell::RefCell::new(Vec::with_capacity(4096));
            times(n, |$i| {
                let mut $out = out.borrow_mut();
                $out.clear();
                $one
            })
        }
    };
}
export!(number, i, out, format::add(i as f64, 2.0, &mut out));
export!(text, _i, out, format::say("hello world", &mut out));
export!(rows, _i, out, format::rows(&mut out));
export!(pass, _i, out, format::count(&mut out));
