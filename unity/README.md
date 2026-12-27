# WebAssembly in Unity

Runs `.wasm` modules in a Unity game, in C# only: with Mono and IL2CPP, on phones too. A plugin in C or Rust, a script engine, or rules of the shop can come as a file, also after the game is in the store. A module reaches its
own memory and the functions that you give it, nothing else. For Unity 2022.3 and 6000.0 and later.

It interprets, so it is for events, rules and small work in a frame, not for heavy work in each frame.

## Install

Unpack the zip into the folder `Packages` of your project, so that `Packages/com.emindeniz99.csharp-wasm-core/package.json` is there. There is no download yet: in a clone of the repository one command writes the package into your project, on Linux or a Mac with Python 3. There is no script for Windows yet. Links on this page that begin with `../`, and names such as `tools/scripts`, lead into the repository: the package does not have them.

```sh
unity/stage.sh MyGame/Packages/com.emindeniz99.csharp-wasm-core
```

*Window > Package Manager > In Project > WebAssembly > Samples* has five samples. Import one, add its component to an empty object and press Play:

- **Orbit**: a plugin in C moves a cube in each frame, and calls two functions of the game.
- **Offer**: JavaScript that [JZ](https://github.com/dy/jz) compiled to WebAssembly chooses an offer of the shop. It gets and gives numbers only.
- **Event**: a weekend offer in TypeScript with windows, a clock and saved data. Needs the package Unity UI, which a project from the command line does not have; the Console says so then. Needs *Exceptions* of the settings, so with *Tiny* the import of its module is an error.
- **JavaScript**: scripts as text, without a build step. QuickJS runs them and comes from an address; the started engine stays on the device.
- **Wasi**: a program that prints, with the WASI of the core or with a plugin of 4 KB in its place, which can come from a server and gives files too. It needs *Services* of the settings.

## Your first plugin

It counts coins and calls the game. In C, with clang and lld (`brew install llvm lld`, or `apt install clang lld`), in a folder that Unity does not look at. On a Mac the command `clang` is Apple's, which cannot make WebAssembly: put the other one first, with `export PATH="$(brew --prefix llvm)/bin:$PATH"`. There is no C library in it: no `string.h` and no `malloc`. [For more than that](https://github.com/WebAssembly/wasi-sdk) take wasi-sdk, or Rust.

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
using WasmCore;

[RequireComponent(typeof(WasmBehaviour))]
public class Game : MonoBehaviour
{
	void Awake()
	{
		var plugin = GetComponent<WasmBehaviour>();
		plugin.FrameFunction = "update";
		plugin.MillionSteps = 5;
		plugin.MillionStepsPerFrame = 1;
		plugin.Megabytes = 4;
		// "iif:": a text, which is its place and its length, and a float. c.Text(0) reads the numbers 0 and 1, so the float is number 2.
		plugin.Imports.Add("game", "show", "iif:", c => { Debug.Log(c.Text(0) + ": " + c.Float(2)); return 0; });
		plugin.Started += p => Debug.Log("coins left: " + p.Call("hit", 2));
	}
}
```

The Console says `ouch: 3`, `coins left: -2`, and each second `a coin came`.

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

### A program with a main

A program with a `main`, in Rust, C, Kotlin or another language, needs WASI: functions to print, for the clock and for random numbers. A new project has them, and the component gives them by itself. In Rust it is `rustc -O -C strip=symbols --target wasm32-wasip1 greet.rs`. Write `_start` into *Start Function*: that is the name of `main` in the file, and without it nothing happens and nothing is said. The Console shows what the program prints.
A program with files needs *Services* and a plugin of 4 KB: the sample Wasi, and [plugins/wasi](../plugins/wasi/README.md).

## Use

1. Put a `.wasm` file below `Assets`. Unity imports it, and an error in it is in the Console at once. The Inspector shows what it exports and imports.
2. Add the component *Scripts > WebAssembly* to an object and give it the file.
3. Write the name of a function in *Start Function* or *Frame Function*. The function of each frame may take the seconds since the last one.

A module that wants functions of the game gets them in C#, in an `Awake` as above, because the module starts in `Start`. Each field of the Inspector has the same name in C# without spaces: *Million Steps* is `MillionSteps`.

`"iif:"` says two whole numbers, a float and no result. The letters are `i` and `l` for 32 and 64 bits, `f` for float and `d` for double. A call takes and gives `long`; `Bits.Of` and `Bits.Float` or `Bits.Double` turn floating point into it and
back. `WasmBehaviour.Create(gameObject, file)` does it without the Inspector, and `new Instance(new Module(file.Bytes), imports)` without the component.

### One class for plugins and scripts

With the tick *One class for all guests* you write no letters for types. Mark a class with `[Guest("game")]`, and its public members are there for plugins in Rust, C, C++ and Go, and for scripts in JavaScript and Lua:

```csharp
[Guest("game")]
public sealed partial class Game
{
	public int Gold { get; private set; } = 100;
	public void Log(string text) { Debug.Log(text); }
}

// in Awake, before the module starts
new Game().AddTo(plugin.Imports);
```

*Tools > WebAssembly > Write Files For Guests* writes `game.wit`, `game.d.ts` and `game.d.lua` for who makes them. `docs/guests.md` of the repository has the types, the limits, and how to run scripts.

### From a file or a server

| *Source* | *Place* |
|---|---|
| Asset | none: the `.wasm` file of the project |
| File | a path on the device; without a root it is below `Application.persistentDataPath`. The folder StreamingAssets of an Android game is no folder of files: use an asset |
| Url | an address. *Modules from a server* of the settings has to be on, as it is in a new project |

**A module of a server stays on the device** under the name in *Signed Name*, also without a key. The next start does not ask the server and works without a network. Raise *Lowest Version* to get a newer module, and put that one on the server first: until it is there, nothing runs. The validator checks a file when
it comes and not at each start. When the device has no room, the module runs, and the Console says that it was not kept.

```csharp Assets/Download.cs
using UnityEngine;
using WasmCore;

public class Download : MonoBehaviour
{
	public string publicKey;    // the text behind "base64:" that sign.mjs prints

	void Awake()
	{
		var plugin = gameObject.AddComponent<WasmBehaviour>();
		plugin.Source = WasmSource.Url;
		plugin.Place = "https://example.com/coins.wasm";
		plugin.SignedName = "coins";
		plugin.LowestVersion = 2;
		plugin.PublicKey = publicKey;
		plugin.FrameFunction = "update";
		plugin.MillionSteps = 5;
		plugin.MillionStepsPerFrame = 1;
		plugin.Megabytes = 4;
		plugin.Imports.Add("game", "show", "iif:", c => { Debug.Log(c.Text(0) + ": " + c.Float(2)); return 0; });
	}
}
```

A download ends in an error after *Timeout Seconds*, 60 at first, or above *Most Megabytes*, 16 at first.

**Sign what comes from outside.** The first command makes a key, once, and prints its public half: the text behind `base64:` is for *Public Key*. The second signs a module for a name and a version.

```sh run
SIGN=Packages/com.emindeniz99.csharp-wasm-core/Tools~/sign.mjs
mkdir -p ../secret ../server
node $SIGN new-key ../secret/key.pem
node $SIGN ../secret/key.pem coins 2 Assets/coins.wasm ../server/coins.wasm
```

Keep the key out of the project and out of the repository. With a public key the component takes only modules that this key signed for *Signed Name*, of *Lowest Version* or a newer one. Needs the tick *Signed modules*; without it a public key is an error, and nothing runs. If you trust your server and use HTTPS, you do not need it.

### Events for a live game

The sample Event shows how a team can give players a new event without a new game. `offer.ts.txt` is the script; `game.d.ts.txt` lists the functions of the game that it may call, and `EventGame.cs` has them. `EventSample.cs` loads the
module from the *Address*, a plain web address, or without one from the project. It keeps the time that the server says in its answer, because a player can change the clock of the device. `EventWindows.cs` makes the windows
in code and loads pictures from their address.

`tools/scripts/build.mjs` in the repository turns a script into a module and says what is wrong with it; `check.mjs` beside it plays a list of tests before players get it. The classes `Script` and `JzScript` of the sample carry texts,
lists and objects between C# and the script. The sample trusts the device with coins and items. A real game asks its server.

### Limits

| Field | At first | What it limits |
|---|---:|---|
| Million Steps | 500 | the start, and each `Call`. Also one call of the frame function, in all its frames together |
| Million Steps Per Frame | 20 | what the frame function takes of one frame. A call that needs more goes on in the next one |
| Megabytes | 64 | the memory of the module, with what the engine keeps of it |
| Lines Per Frame | 100 | what the module may print into the Console in a frame; one more line says how many were left out |

**Set them much lower for a small plugin**, as above: at first an endless loop holds the game up for a second. A step is about one instruction. On a server's processor a million steps took 2 ms as IL2CPP code. `WasmBehaviour.Update` of the sample Orbit took 0.006 ms on an iPad and 0.035 ms on a Moto. The core counts steps and not time, so the same call ends at the same place on each device. A
module that reaches a limit ends in an error, and the game goes on.

### When something is wrong

The Console says the name of the module, what the component wanted to do and why it could not: `WebAssembly: shop: could not call update, which is not called any more: Trap: unreachable`. After an error in the function of a frame
that function is not called any more; `Error` of the component has the text. `Call` gives the `WasmTrap` to you.

| The error has | What it means, and what to do |
|---|---|
| `unknown import: game.show, a function "iif:"` | The module wants a function that nobody gives. Call `Imports.Add("game", "show", "iif:", ...)` in `Awake`, with just this name and this type. Small and capital letters count |
| `incompatible import type: game.show, a function "iif:"` | The function is there with another type. The quoted one is the right one |
| `unknown import: wasi_snapshot_preview1...` | A program with a `main`, and the tick *WASI* is off |
| `the module exports no function Update` | A wrong name. The Inspector of the `.wasm` file shows the names |
| `the function takes 2 arguments and got 1` | `Call` got too few or too many numbers. A text takes two |
| `the module gives a C# function fewer arguments than it needs` | `c.Text(1)` or `c.Int(2)` reads behind the last number. `c.Text(0)` takes the numbers 0 and 1 |
| `out of fuel` | One call took more steps than *Million Steps*: a loop without an end, or a limit that is too low. The engine calls its steps fuel |
| `too much memory` | *Megabytes* is reached |
| `unreachable` | The module ended itself, as Rust does after a panic, also when it gets no more memory |
| `out of bounds memory access` | A wrong pointer in the plugin, or a function that calls itself without an end |
| `magic header not detected` | This is no `.wasm` file: a page of the server that says "not found", a file that is still zipped, or the text form, `.wat` |
| `unexpected end` | A part of the file is missing |
| `unknown binary version` | [A component](../docs/components.md) and not a module |
| `a part that WASM_NO_... took out` | A tick of *Project Settings > WebAssembly*, and the error in the editor names it |
| `illegal opcode` | Often the old exceptions, which many compilers still make: [what to tell them](../docs/languages.md#old-exceptions) |

A result with a point comes as its bits: `Bits.Float(b.Call("half", Bits.Of(3f)))`. A plain 3 for a `float` is a wrong number and no error.

Under the error stand the functions of the module that ran, the last one first, such as `at buy (shop:wasm-function[12]:0x1a2)`. The number at the end is the place in the file; `node tools/where.mjs shop.wasm 0x1a2` of the repository gives the line of the source, when your compiler wrote a source map, a file that knows the line of each instruction. AssemblyScript does.

**For C and Rust** build the same source once more: in C with `-g`, in Rust with `-g` in place of `-C strip=debuginfo`. That file is large. Keep it, and ship the small one; the numbers are the same. Then `wasm-tools addr2line shop-g.wasm 0x1a2` says the line, after `cargo install wasm-tools`.
A panic in Rust shows as `unreachable`, and its first lines are of Rust's library: look up the first one with a name of your own.
The address 0 is memory like any other, so a null pointer in C is no error.
`trap.Report()` is the same as a short text that a finished game can send home. It has nothing of what the player did, but the message of an exception of your own C# is in it.

## What is in the game

### The smallest app

1. *Project Settings > WebAssembly*: choose **Tiny** and press Apply. With the stripping level High a phone downloads 75 KB more with it and 148 KB with Full; with Minimal, Unity's default, 122 and 190. These are the numbers of that page.
2. Leave the tick *Modules from a server* off when nothing else in the game uses `UnityWebRequest`. It can bring 620 KB, more than the whole engine, and is on in Full.
3. *Player > Managed Stripping Level*: High. Nothing here needs a `link.xml`. Try the whole game with it, because it also takes code out of your other packages.
4. Send script engines and libraries as modules from a server.

### The choices

A new project has each finished part of WebAssembly. *Project Settings > WebAssembly* begins with one choice, says what each costs with the stripping level of your project, and how much Tiny saves:

- **Full**: everything.
- **Tiny**: what an app must have from its first day, because no download can bring it later: the core with the validator, kept modules, services (files, time, random numbers), memory in pieces, pausing, and stacks for plugins that bring tasks. The rest can come as plugins or be converted on the way:
  WASI, joining, a second memory, saved starts. Modules with SIMD, exceptions, tail calls or objects do not run in it. For *Url* take the tick *Modules from a server*.
- **Custom**: a tick for each part, with its KB, what it is for, and what happens without it.

**Programs for threads** has a tick of its own too: atomic instructions and shared memories, so that a module that was built for threads runs on one ([how](../docs/atomics.md)).

**One class for all guests** and **Component Model** have ticks of their own and are in neither: a game needs them only when its code uses them. **Signed modules** too, because it is no part of WebAssembly and no expert has checked its code.

**Modules from a server can cost much more than the page says for them.** They use `UnityWebRequest`. If nothing else in the game does, a phone downloads some 620 KB more, about 400 of them Unity's own C++. The tick is on all the same: a game
with advertising, scores or saved games on a server pays for `UnityWebRequest` already, and a component whose source *Url* did not work in a new project would be a riddle. For an address with `http://` Unity has a setting of its own, *Allow downloads over HTTP*. If your modules are all assets, take it away.

A module that needs a part that is off gets an error with the symbol of that part, when its file is imported. A finished game says only what failed, so look in the editor. **Apply** writes all changes at once, as scripting define symbols
for all platforms, and Unity compiles once. A build script can set them too: `WASM_NO_VALIDATOR`, `WASM_NO_SIMD` with `WASM_NO_RELAXED_SIMD`, `WASM_NO_EXCEPTIONS`, `WASM_NO_TAIL_CALLS`, `WASM_NO_GC`, `WASM_NO_FUNCTION_REFERENCES` with `WASM_NO_GC`, `WASM_NO_MEMORIES`, `WASM_NO_PIECES`, `WASM_NO_SERVICES`, `WASM_NO_LOADER`, `WASM_NO_WASI`, `WASM_NO_SNAPSHOTS` with `WASM_NO_SAVED_START`, `WASM_NO_PAUSE` with `WASM_NO_STACKS`, `WASM_NO_JOIN`, `WASM_NO_TRACES`, `WASM_NO_URL`, `WASM_SIGNATURES` for signed modules, `WASM_ATOMICS` for programs for threads, `WASM_GUESTS` for classes with `[Guest]`, with `WASM_NO_GUEST_PLUGINS` or `WASM_NO_GUEST_SCRIPTS` when only one kind of guest uses them, and `WASM_COMPONENTS` for components.

A module that comes with the game can run as C# of its own, for scripts five to six times as fast: `tools/to-csharp` of the repository writes that file. It needs the symbol `WASM_COMPILED`, which has no tick on the page, and a folder with an Assembly Definition Reference to `WasmCore`.

The importer checks each asset with the validator, and the game does not check it again. If all your modules are assets, take the tick away for the release and leave it while you work: without it the importer does not check either.

All stripping levels work, Minimal to High, and no `link.xml` is needed: nothing here is found by its name at run time but the messages of Unity.

## Saved starts

A script engine with a library of the game has much to do before the first script. **Do that on your computer, if you can:** [tools/started](../tools/started/README.md) makes a module of the started engine. It is fast at the first start too, you can sign it, and the app needs nothing for it.

When the start needs the player's device, or the tool refuses the module, add the component *Scripts > WebAssembly Saved Start* beside the first one: the first start does it and saves the state on the device, and the next ones go on
from there. On a server's processor QuickJS with a library of 52 KB was ready after 5 ms instead of 173. On a phone, a Moto, QuickJS without a library took 9 ms from a saved state and 47 without.

```csharp
var saved = gameObject.AddComponent<WasmSavedStart>();
saved.Version = 3;
saved.First = instance => { scripts.First(instance); scripts.Run(library); };
```

*Functions* of the component calls functions of the module without any C#. Raise *Version* when the library or the functions of the game change. A new module needs no new version, and a damaged file is written again.

- What belongs to every start goes into `Started`. The state has the seed of random numbers too, so a script engine draws the same ones at each start: the sample JavaScript gives it `Random.value` of Unity.
- The file is in `Application.temporaryCachePath`: the device may delete it, and then the next start is a first one.
- A player who changes the file changes what the scripts do, as with every file on a device. Let a server decide what is worth money, and keep secrets out of the engine.

## Saved states, and pausing

`b.Instance.Save()` gives the state of a module as bytes. To go on from one, set `Make` before the component starts:

```csharp
b.Make = (module, imports, store) => Instance.Continue(state, module, imports, store);
```

A call of *Frame Function* that needs more than *Million Steps Per Frame* goes on in the next frame, and the function is called again after its end, with the seconds since the last call. The game draws and plays meanwhile. `Call` of the
component still ends in an error at its limit. For a call of your own that takes several frames, ask the engine:

```csharp
Execution call = b.Instance.Begin("solve", 42);
while (!call.RunFor(2)) yield return null; // two milliseconds in each frame
Debug.Log(call.Result);
```

Several calls can be paused at the same time, and they do not wait for each other. A *Frame Function* that is in the middle of its work goes on beside `solve`.

A C# function may give its result later, such as after a download. It says so with `Pending later = c.Wait();`, and `later.Done(result)` lets the module go on in the next frame. The module sees a plain call.

## What was tried

`unity/check.sh` compiles the package with the compilers of Unity 2022.3 and 6000.0, with and without the ticks, and plays the component, the importer, the page and the samples on a stand-in for Unity. `unity/il2cpp.sh` does it with Unity's
own linker and il2cpp at all four stripping levels. The samples Orbit, Offer and Event of a first version ran in the editors 2022.3 and 6000.3, on an iPad, on an Android phone and as WebGL. **What came after that was not tried there**: the sample
JavaScript, saved starts, the plugin for WASI and the repairs of Orbit and Event. [MAC.md](MAC.md) has the steps.
