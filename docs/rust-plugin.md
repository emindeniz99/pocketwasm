# You write a plugin in Rust, and never saw the game

You need Rust, `rustup target add wasm32-unknown-unknown`, and the .NET SDK 10 to play the plugin. You do not need Unity or the game.

**A plugin is one `.wasm` file.** The game loads it, calls functions of yours, and gives you functions of its own. Nothing else is there: no files, no network, no clock, no threads. `println!` writes into nothing.

## Ask the team of the game

- **Which functions the game gives,** with their types and the name in front, here `game`.
- **Which functions of yours it calls,** and when: once, each frame, at a touch.
- **Whether it calls `app_event`,** in which you save [when the app goes to the background](doors.md#what-the-app-tells-a-module). A game in Unity does it by itself.
- **The limits:** `Fuel`, the steps of one call, and `Bytes`, the memory. A step is about one instruction.
- **The parts that their game left out.** Plain Rust needs none of them. Do not turn on target features such as `simd128` before you asked.
- **How a text goes from the game to you,** if one does. [One way](net.md#a-server-with-plugins-of-customers), with a function `make`.

The game in this example gives `game.log(text)`, `game.coins()` and `game.pay(amount)`, and calls `buy(item)` when the player touches something in the shop.

## The plugin

```sh run
cargo new --lib shop
```

```toml shop/Cargo.toml
[package]
name = "shop"
version = "0.1.0"
edition = "2021"

[lib]
crate-type = ["cdylib", "rlib"]

[profile.release]
opt-level = "s"
lto = true
panic = "abort"
strip = "debuginfo"
```

Keep what you decide apart from the functions of the game. Then your computer can test it without WebAssembly:

```rust shop/src/lib.rs
/// What the game can do for this plugin.
pub trait Game {
    fn log(&self, text: &str);
    fn coins(&self) -> i32;
    fn pay(&mut self, amount: i32);
}

const PRICES: [i32; 3] = [50, 120, 300];

/// Gives how many coins are left, or -1 when there are too few.
pub fn buy(game: &mut impl Game, item: usize) -> i32 {
    let price = PRICES[item];
    if game.coins() < price {
        game.log(&format!("item {item} costs {price}, and there are {}", game.coins()));
        return -1;
    }
    game.pay(price);
    game.coins()
}

/// The door between the plugin and the real game.
#[cfg(target_arch = "wasm32")]
mod door {
    mod game {
        #[link(wasm_import_module = "game")]
        extern "C" {
            pub fn log(text: *const u8, length: usize);
            pub fn coins() -> i32;
            pub fn pay(amount: i32);
        }
    }

    struct Real;
    impl super::Game for Real {
        fn log(&self, text: &str) { unsafe { game::log(text.as_ptr(), text.len()) } }
        fn coins(&self) -> i32 { unsafe { game::coins() } }
        fn pay(&mut self, amount: i32) { unsafe { game::pay(amount) } }
    }

    #[no_mangle]
    pub extern "C" fn buy(item: u32) -> i32 {
        // Without this line a panic says nowhere why.
        std::panic::set_hook(Box::new(|why| super::Game::log(&Real, &why.to_string())));
        super::buy(&mut Real, item as usize)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    struct Purse(i32);
    impl Game for Purse {
        fn log(&self, text: &str) { println!("{text}") }
        fn coins(&self) -> i32 { self.0 }
        fn pay(&mut self, amount: i32) { self.0 -= amount }
    }

    #[test]
    fn takes_the_price() { assert_eq!(buy(&mut Purse(200), 1), 80) }

    #[test]
    fn sells_nothing_on_credit() { assert_eq!(buy(&mut Purse(10), 0), -1) }
}
```

```sh run
cd shop
cargo test --quiet
cargo build --release --target wasm32-unknown-unknown
```

The file is `target/wasm32-unknown-unknown/release/shop.wasm`. That is what the team gets.

## A game of 20 lines

It takes the place of the real one and runs your file on the same engine. Ask the team for theirs: the names, types and limits have to be those of the game. `WASM` is the folder of [this project](README.md#see-it-in-a-minute).

```sh run
cd ..
dotnet new console -o play
dotnet add play reference $WASM/src/PocketWasm/PocketWasm.csproj
```

```csharp play/Program.cs
using PocketWasm;

int coins = 200;
// "ii:" takes two whole numbers and gives none, ":i" takes none and gives one.
var imports = new Imports()
    .Add("game", "log", "ii:", c => { Console.WriteLine("log: " + c.Text(0)); return 0; })
    .Add("game", "coins", ":i", c => coins)
    .Add("game", "pay", "i:", c => { coins -= c.Int(0); return 0; });
try
{
    var module = new Module(File.ReadAllBytes(args[0])) { Name = "shop" };
    var plugin = new Instance(module, imports, new Store(new Limits { Fuel = 5_000_000, Bytes = 4 << 20 }));
    foreach (string item in args[1..])
        Console.WriteLine($"buy({item}) = {(int)plugin.Call("buy", int.Parse(item))}");
}
catch (WasmTrap trap)
{
    Console.WriteLine(trap.Report());
}
```

```sh run
dotnet run --project play shop/target/wasm32-unknown-unknown/release/shop.wasm 1 2
```

```text
buy(1) = 80
log: item 2 costs 300, and there are 80
buy(2) = -1
```

## What a mistake looks like

Buy the item 7, which is not there:

```sh run
dotnet run --project play shop/target/wasm32-unknown-unknown/release/shop.wasm 7 | head -3
```

```text
log: panicked at src/lib.rs:12:17:
index out of bounds: the len is 3 but the index is 7
Trap: unreachable
```

The first two lines come from the hook in `door`, and only when the game has a function for a log. **Without the hook there is `Trap: unreachable` alone,** and below it the functions that ran, `at buy (shop:wasm-function[15]:0x83a)`. The line of such a place, after `cargo install wasm-tools`:

```sh
CARGO_PROFILE_RELEASE_DEBUG=1 CARGO_PROFILE_RELEASE_STRIP=none cargo build --release --target wasm32-unknown-unknown --target-dir target/lines
wasm-tools addr2line target/lines/wasm32-unknown-unknown/release/shop.wasm 0x83a
```

| It says | You did |
|---|---|
| `unknown import: game.pays` | a name that the game does not give |
| `incompatible import type: game.coins ... has to give it as "l:i"` | other types than the game. The text in quotes is what your file asks for: i is `i32`, l `i64`, f `f32`, d `f64`, results behind the colon |
| `the module exports no function buy` | no `#[no_mangle]`, or no `pub extern "C"` |
| `out of fuel` | a loop without end, or more work than the game allows for one call |
| `call stack exhausted` | functions that call each other too deep |
| `unreachable, after Limits.Bytes allowed no more memory` | more memory than the game allows. Rust keeps 1 MB for its stack from the start; `RUSTFLAGS="-C link-arg=-zstack-size=65536"` makes that 64 KB |
| `time not implemented on this platform`, `operation not supported on this platform` | asked for the clock, a thread or a file. The game has to give you a function for it |
| nothing, and a wrong number | a sum that was too large: a release build of Rust goes on from the other end. `cargo test` stops there |

## Before you send it

- **Play it with the limits of the game** and not with more. The report of a trap says `steps` and `bytes`.
- **Keep the source of each file that you send.** The numbers in a report from a player fit that build alone.
- **A plugin keeps its variables between calls** as long as the game keeps it. A new version begins from nothing, unless the game gives you a function to save. [How the game changes from one to the next](new-version.md).
- **A trap in the middle of a call leaves your variables as they are there.** Most games start the plugin again then.
- [More about types, texts and errors](use.md), as the game sees them, and [texts, lists and records without places in memory](components.md), when the game takes components.
