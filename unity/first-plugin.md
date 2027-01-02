# Your first plugin in Unity

**A script in JavaScript or Lua needs no compiler:** [Your first script](first-script.md). This page is for a plugin in C or Rust, which runs many times as fast.

You need the package in your project: [Install](README.md#install).

It counts coins and calls the game. You write one file in C or Rust, make a `.wasm` file of it, and write one script in C#. All commands run in the folder of your Unity project, the one with `Assets` in it.

In C you need clang and lld (`brew install llvm lld`, or `apt install clang lld`). On a Mac the command `clang` is Apple's, which cannot make WebAssembly and says `unable to execute command`: put the other one first with `export PATH="$(brew --prefix llvm)/bin:$PATH"`. The source goes into `Plugins~`, a new folder: Unity does not look at names with `~` at the end. There is no C library in it: no `string.h` and no `malloc`. [For more than that](https://github.com/WebAssembly/wasi-sdk) take wasi-sdk, or Rust.

```c Plugins~/coins.c
__attribute__((import_module("game"), import_name("show"))) void show(const char *text, int length, float value);
static float time;
static int coins;
static char text[256];

__attribute__((export_name("update"))) void update(float seconds)
{
	time += seconds;
	if (time >= 1) { time -= 1; coins++; show("a coin came", 11, coins); }
}

__attribute__((export_name("hit"))) int hit(int damage) { show("ouch", 4, damage * 1.5f); return coins -= damage; }

// Room for a text that the game gives, or 0 when it is too long.
__attribute__((export_name("room"))) char *room(int length) { return length <= sizeof text ? text : 0; }
__attribute__((export_name("greet"))) void greet(int length) { show(text, length, 0); }
```

```sh run
clang --target=wasm32 -Oz -ffreestanding -fno-builtin -nostdlib -Wl,--no-entry Plugins~/coins.c -o Assets/coins.wasm
```

Or the same in Rust, after `rustup target add wasm32-unknown-unknown`:

```rust Plugins~/coins.rs
#[link(wasm_import_module = "game")]
extern "C" { fn show(text: *const u8, length: usize, value: f32); }
fn say(text: &str, value: f32) { unsafe { show(text.as_ptr(), text.len(), value) } }
static mut TIME: f32 = 0.0;
static mut COINS: i32 = 0;

#[no_mangle] pub unsafe extern "C" fn update(seconds: f32) {
	TIME += seconds;
	if TIME >= 1.0 { TIME -= 1.0; COINS += 1; say("a coin came", COINS as f32); }
}
#[no_mangle] pub unsafe extern "C" fn hit(damage: i32) -> i32 { say("ouch", damage as f32 * 1.5); COINS -= damage; COINS }

static mut TEXT: [u8; 256] = [0; 256];
#[no_mangle] pub unsafe extern "C" fn room(length: usize) -> *mut u8 { if length <= 256 { &raw mut TEXT as *mut u8 } else { std::ptr::null_mut() } }
#[no_mangle] pub unsafe extern "C" fn greet(length: usize) { show(&raw const TEXT as *const u8, length, 0.0) }
```

```sh run
rustc --edition 2021 --target wasm32-unknown-unknown --crate-type cdylib -O -C strip=debuginfo -C link-arg=-zstack-size=65536 Plugins~/coins.rs -o Assets/coins-rust.wasm
```

Then put this script on an empty object, pull `coins.wasm` onto *Asset* of the component **WebAssembly** that comes with it, and press Play:

```csharp Assets/Game.cs
using UnityEngine;
using PocketWasm;

[RequireComponent(typeof(WasmBehaviour))]
public class Game : MonoBehaviour
{
	void Awake()
	{
		var plugin = GetComponent<WasmBehaviour>();
		plugin.FrameFunction = "update";
		plugin.MillionSteps = 5;
		plugin.MemoryMegabytes = 4;
		// "iif:": a text, which is its place and its length, and a float. c.Text(0) reads the numbers 0 and 1, so the float is number 2.
		plugin.Imports.Add("game", "show", "iif:", c => { Debug.Log(c.Text(0) + ": " + c.Float(2)); return 0; });
		plugin.Started += p => Debug.Log("coins left: " + p.Call("hit", 2));
	}
}
```

The Console says `ouch: 3`, `coins left: -2`, and each second `a coin came: ` with the number of coins.

**To give it a text**, ask the plugin for room in its memory, write there, and call it:

```csharp
void Greet(WasmBehaviour plugin, string name)
{
	byte[] text = System.Text.Encoding.UTF8.GetBytes(name);
	int at = (int)plugin.Call("room", text.Length);
	if (at == 0) return;    // too long
	plugin.Instance.Memory.Write(at, text);
	plugin.Call("greet", text.Length);
}
```

## The app goes to the background

A phone may end it there without another word. A plugin that exports `app_event` hears of it in time to save, and your C# does nothing for that. In C:

```c
__attribute__((export_name("app_event"))) void app_event(int what) { if (what == 1) show("saved", 5, coins); }
```

In Rust:

```rust
#[no_mangle] pub unsafe extern "C" fn app_event(what: i32) { if what == 1 { say("saved", COINS as f32); } }
```

1 is "it goes to the background". It also hears that the app is back, that memory is short, and that the plugin itself ends: [all numbers, and how long it may take](../docs/doors.md#what-the-app-tells-a-module).

## One class for plugins and scripts

With the tick *One class for all guests* in [the settings](settings.md#other-ticks) you write no letters for types. Mark a class with `[Guest("wallet")]`, and its public members are there for plugins in Rust, C, C++, Go and Kotlin, and for scripts in JavaScript and Lua:

```csharp Assets/Wallet.cs
using UnityEngine;
using PocketWasm;

[Guest("wallet")]
public sealed partial class Wallet
{
	public int Gold { get; private set; } = 100;
	public void Log(string text) { Debug.Log(text); }
}
```

In `Awake`, before the module starts:

```csharp
new Wallet().AddTo(plugin.Imports);
```

**For a script** go on in [Your first script](first-script.md). **For a plugin,** *Tools > WebAssembly > Write Files For Guests* asks for a folder once and writes `wallet.wit` for Rust, C, C++ and Go and `wallet.kt` for Kotlin, now and after each compile that changes the class. Take a folder outside of `Assets`: Unity builds a `.kt` file from there into an Android app, so it writes none there. `docs/compiled-plugins.md` of the repository says what to do with them, and `docs/guests.md` which types a class may have.

## When something is wrong

The Console says the name of the module, what the component wanted to do and why it could not: `WebAssembly: shop: could not call update, which is not called any more: Trap: unreachable`. After an error in the function of a frame
that function is not called any more; `Error` of the component has the text. `Call` gives the `WasmTrap` to you.

It works on your computer and not on a phone? Make a *Development Build*. The Console then also says which tick or which field of the component it is, and when a module comes from the device and not from the server.

| The error has | What to do |
|---|---|
| `The type or namespace name 'Guest' could not be found`, or `'ScriptHost'` | Take the tick *One class for all guests* in *Project Settings > WebAssembly*, *Apply* |
| `unknown import: game.show. Imports.Add has to give it as "iif:"` | Call `Imports.Add("game", "show", "iif:", ...)` in `Awake`, with this name and this type. Small and capital letters count |
| `incompatible import type: game.show` | The function is there with another type. The quoted one is right. A plugin for another version of the game says this too |
| `unknown import: guest:wallet/wallet.gold` | The plugin wants [a class of the game](#one-class-for-plugins-and-scripts). Call its `AddTo` in `Awake`, or the plugin is for a newer version of the class |
| `the module exports no function Update` | A wrong name. The next line names those that are there |
| `takes version 3, which this device kept` | No error: it did not ask the server. For a newer one raise [*Lowest Version*](server.md) |
| `memory too large: it begins with 2 MB` | *Memory Megabytes* of the component is too low |
| `it has the signature ii:i. A start function takes nothing` | A function with numbers is for `Call` in C# |
| `the function takes 2 arguments and got 1` | `Call` got too few or too many numbers. A text takes two |
| `the module gives a C# function fewer arguments than it needs` | `c.Text(1)` or `c.Int(2)` reads behind the last number. `c.Text(0)` takes the numbers 0 and 1 |
| `out of fuel` | A loop without an end. If you find none, raise *Million Steps*, or *Million Steps For Long Work* for the start and for `Begin` |
| `unreachable` | The module ended itself, as Rust does after a panic |
| `out of bounds memory access` | A wrong pointer in the plugin, or a stack that is too small |
| `Assembly with name 'PocketWasm' already exists`, or hundreds of warnings `CS0436` | Two copies of the engine: the package, and its C# files in `Assets`. Delete those in `Assets` |
| `Multiple scripted importers are targeting the extension 'wasm'` | Another package reads `.wasm` files too, and Unity takes neither. Only one of them can stay in the project |
| `no .wasm file. A web page, zipped, text?` | A page of the server that says "not found", a file that is still zipped, or `.wat` |
| `a component, for ComponentFile and WASM_COMPONENTS` | [A component](README.md#use) and not a module |
| `illegal opcode` | Often the old exceptions, which many compilers still make: [what to tell them](../docs/languages.md#old-exceptions) |

A part that is not in the game is named with its tick. Under the error stand the functions of the module that ran, the last one first, such as `at buy (shop:wasm-function[12]:0x1a2)`. The number at the end is the place in the file; `node tools/where.mjs shop.wasm 0x1a2` of the repository gives the line of the source, when your compiler wrote a source map, a file that knows the line of each instruction. AssemblyScript does.

**For C and Rust** build the same source once more: in C with `-g`, in Rust with `-g` in place of `-C strip=debuginfo`. That file is large. Keep it, and ship the small one; the numbers are the same. Then `wasm-tools addr2line shop-g.wasm 0x1a2` says the line, after `cargo install wasm-tools`.
A panic in Rust shows as `unreachable`, and its first lines are of Rust's library: look up the first one with a name of your own. [One line in the plugin](../docs/rust-plugin.md#what-a-mistake-looks-like) makes it say why.
The address 0 is memory like any other, so a null pointer in C is no error.
A float that arrives as 0 was often a plain `3` in `Call`: write [`Bits.Of(3f)`](../docs/use.md#errors).
`trap.Report()` is the same as a short text that a finished game can send home. It has nothing of what the player did, but the message of an exception of your own C# is in it.

## It runs in the editor and fails on the phone

**First read what the phone says.** Tick *Development Build* in the build settings: then an error also says where the missing tick is. On Android `adb logcat -s Unity` prints the Console of the phone. An iPhone shows it in Xcode, when Xcode started the app. The line begins with `WebAssembly:`. In a game that players have, show or send `Error` of the component.

| The phone says | Why there and not in the editor | Do this |
|---|---|---|
| `the module needs a part that WASM_NO_... took out of this build` | a build script set other [defines](settings.md#what-is-in-the-game) than the page *WebAssembly*, or the module came from a server and nobody imported it | tick that part in [the settings](settings.md#what-is-in-the-game), or build the module without it |
| `modules from a server are not in this game` | the same, for *Modules from a server* | the same |
| `Could not find ...` with *Source* on *File* | StreamingAssets is no folder on Android | make it an [asset](server.md) |
| `could not load it: Insecure connection not allowed` | the address begins with `http://`, which Unity refuses in a build | `https://` |
| `out of fuel` in a call that went well in the editor | the steps are the same on each device, so the module got other values, such as another save | log what goes into the call |
| nothing, and frames take long | a cheap phone took seven times as long for the same steps as an iPad | lower *Milliseconds Per Frame*, 2 at first, and call less in each frame: what your own functions do counts too |
| nothing, and the app is gone | the stack of a thread was full, often in a C++ configuration *Debug* | [what a thread needs](../docs/use.md#what-a-thread-needs) |

**The build itself fails:**

| Unity says | Do this |
|---|---|
| `Il2CppSetOption` or `Unity.IL2CPP.CompilerServices` could not be found | copy `Runtime/Checks.cs` of the package beside the file that you took from `plugins` or `samples`, [once for each assembly](settings.md#webgl) |
| `script class layout is incompatible between the editor and the player` | a define is set for the player alone. Set it in *Project Settings > WebAssembly*, which writes it for all platforms, and build again |
| `WASM_COMPONENTS needs pausing` | components need the tick *Pausing* |

It fails with none of these lines? `trap.Report()` and the module are what a [report of a bug](../CONTRIBUTING.md#a-bug) needs.

## Without an editor at hand

`unity/check.sh` in the repository plays the package, its component and its samples on a stand-in for Unity, in about a minute. `python3 test/Pages/pages.py` plays the script above too. Both need .NET 10, clang, lld and Node; the second also Rust and `wasm-tools`. They show no picture and say nothing about a phone.
