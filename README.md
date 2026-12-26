# csharp-wasm-core

A small WebAssembly engine in safe C#, for Unity and .NET. It runs `.wasm` files, which compilers of Rust, C, TypeScript and other languages make. These pages call such a file a module, or a plugin.

**For you** if your game or server has to take new rules, events or plugins without a new version of the app, also on iPhones.

**It is not** for heavy work in each frame, because it interprets and makes no machine code. It is no script language: QuickJS or Lua run on it as modules. It is not finished: there is no release yet.

| | |
|---|---|
| **Small** | adds 62 to 68 KB to a game's download with its validator, 194 to 200 KB with every part. [Table](#what-it-runs-and-what-each-part-adds) |
| **Complete** | passes all official tests of WebAssembly 3.0 that are about the binary format, 64,201 of them, and all 1,876 of the Component Model. No threads |
| **Closed** | a module reaches its own memory and the functions that you give it. Time, memory and stack have limits. No `unsafe`, no reflection, no native code |
| **Slow** | it interprets. A program in C takes about twice as long as on [wasm3](https://github.com/wasm3/wasm3), a fast interpreter in C. [Numbers](docs/research/2026-12-26-speed.md) |
| **New** | begun on 2026-12-25. No finished game uses it, a first version ran on one Android phone, one iPad and in a browser, and names can still change |

## Begin here

To see it work first, go to [Try it](#try-it): five minutes, with .NET alone.

| You are | Read |
|---|---|
| a Unity programmer who wants one plugin in a game | [WebAssembly in Unity](unity/README.md) |
| a Unity programmer who wants the smallest app, and the rest from a server | [The smallest app](unity/README.md#the-smallest-app) |
| a .NET programmer, with a server perhaps | [In a .NET program or server](docs/net.md) |
| a designer, or a programmer beside one: offers, a wheel of fortune, a treasure hunt in a finished game | [From an idea to a phone](tools/scripts/docs/idea-to-phone.md) |
| somebody with a program in Rust, C, Go or Kotlin that has a `main` | [A program with a main](docs/net.md#a-program-with-a-main) |
| somebody with a component, a `.wasm` file whose functions take texts, lists and records | [Components](docs/components.md) |
| looking for the right language for plugins | [Which language](docs/languages.md) |

## Try it

You need the [.NET SDK 10](https://dotnet.microsoft.com/download) and no other tool. There is no package to download yet, so your project uses the source. If you do not have this folder yet, get it:

```sh
git clone https://github.com/emindeniz99/csharp-wasm-core
```

Stay in the folder that `csharp-wasm-core` lies in, and make a new project beside it:

```sh run
dotnet new console -o hello
dotnet add hello reference csharp-wasm-core/src/WasmCore
```

Put this into `hello/Program.cs`, in place of what is there. The plugin says something through a function of yours, `say`, and has a function of its own, `add`:

```csharp hello/Program.cs
using System;
using WasmCore;

// A plugin of 109 bytes. Yours is File.ReadAllBytes("plugin.wasm").
byte[] file = Convert.FromBase64String("AGFzbQEAAAABDAJgAn9/AGACf38BfwIMAQRnYW1lA3NheQAAAwIBAQUDAQABBxACBm1lbW9yeQIAA2FkZAABCg8BDQBBCEEVEAAgACABagsLGwEAQQgLFUhlbGxvIGZyb20gdGhlIHBsdWdpbg==");
var imports = new Imports().Add("game", "say", "ii:", c => { Console.WriteLine(c.Text(0)); return 0; });
var store = new Store(new Limits { Fuel = 5_000_000, Bytes = 4 << 20 });   // steps for each call, and bytes in all
var instance = new Instance(new Module(file), imports, store);
Console.WriteLine(instance.Call("add", 2, 3));
```

```sh run
dotnet run --project hello
```

```text
Hello from the plugin
5
```

`"ii:"` is the type of `say`: two whole numbers and no result. A text goes as two numbers, its place in the plugin's memory and its length, and `c.Text(0)` reads it. A step is about one instruction. Without limits an endless loop runs for ten billion steps, about half a minute.

**Next:** [write that plugin yourself, in Rust](docs/net.md#a-first-plugin) or [in C, for Unity](unity/README.md#your-first-plugin).

**In Unity**, 2022.3 or 6000.0 and later, one command puts the package into your project: [Install](unity/README.md#install).

## Why

- **The download.** Script engines in C# add 0.7 MB and more to a game. With this core a script engine comes as a file, when the game needs it.
- **iPhones.** An app may not make machine code while it runs, and native plugins have to be built for each device. This core is C# that Unity compiles with the game.
- **Existing engines are larger.** In a Unity game [WaaS](https://github.com/ruccho/WaaS) 0.5.0 adds 1.08 MB and [WACS](https://github.com/kelnishi/WACS) 0.18.1 adds 1.94 MB. WACS runs scripts in QuickJS about a fifth faster than this core. [All numbers](docs/research/2026-12-26-speed.md), of one day and one machine: measure your own game.

Use it for events, rules and plugins, not for work in each frame. A module that you know when you build the game can be part of it as C#, and is then 7 to 10 times as fast: [tools/to-csharp](tools/to-csharp/README.md).

**Modules of strangers:** nobody from outside has attacked the engine yet. [SECURITY.md](SECURITY.md) says what was tried and what counts as a hole.

## Use

- **A wrong or hostile module ends in a `WasmTrap`**. So does `Call` with a name that the module does not export: its `Kind` is `Unlinkable`. Too few or too many arguments are an `ArgumentException`, and `Memory` is null in a module that exports none. A trap's `Kind` says why (`Engine` is a fault of this library: please report it), and `Calls` says where: `at buy (shop 3:wasm-function[12]:0x1a2)`, as a browser prints it. `Report()` is a short text to log or send home. The line of the source comes from `tools/where.mjs` [with a source map](docs/research/2026-12-26-where-a-trap-was.md), and from `wasm-tools addr2line` for Rust and C. An exception of your own function passes through the module unchanged.
- **`"ii:"` is the type of a function**: two whole numbers of 32 bits, no result. A text takes two of them, its place and its length: `c.Text(0)` reads both. The next number is then `c.Int(2)`, `c.Float(2)` or `c.Double(2)`. l is 64 bits, f and d are float and double, which cross as `Bits.Of(1.5)` and `Bits.Double(x)`.
- **A place in memory** that a module gives you can be anywhere. `c.Text(0)`, `c.Bytes(0)`, `Memory.Read` and `Memory.Write` check it. When the module also chooses how much work you do, take fuel for it: `c.Spend(length)`.
- **Memory exists where somebody wrote to it**, in pieces of 64 KB. QuickJS holds 384 KB of its 1,344 KB after the start. A large event takes more, and `instance.Restore(state)` gives it back. [How it works and what it costs](docs/memory.md).
- **States.** `byte[] state = instance.Save()`, then `instance.Restore(state)`, or `Instance.Continue(state, module, imports)` for a new instance that starts there. QuickJS is ready after 4 ms instead of 11 that way.
- **A start that takes long**, such as a script engine with a library of the game: do it once on your computer. [tools/started](tools/started/README.md) writes a module that stands where the start ended, and the game downloads it as any other.
  QuickJS with a library of 52 KB is ready after 5 ms instead of 160, at the first start on a device too, and the app has nothing for it.
- **Saved starts** are for what only the device can do, and for modules that the tool refuses. `new SavedStart(path, version).Start(module, imports, () => new Store(), first)` does `first` once, saves the state in a file and goes on from it at the next starts.
  A damaged file, or one of another module or version, is not used. [What a file can do and what it brings along](docs/research/2026-12-25-saved-start.md). `WASM_NO_SAVED_START` takes it out.

**A call can take many frames.** `Begin` makes it, and nothing runs before `RunFor` or `Run`:

```csharp
Execution call = instance.Begin("eval", script);
while (!call.RunFor(2)) yield return null;   // two milliseconds in each frame; Run(100000) counts steps instead
long result = call.Result;
```

**`Limits.Fuel` does not end a call in slices**, because each slice has its own steps. For code that you do not trust, count the slices and call `call.Stop()`, as [the server](docs/net.md#a-server-with-plugins-of-customers) does.

A C# function can say that its result comes later. The module sees a plain call, so a script writes `let page = load(url)` and needs no promise:

```csharp
imports.Add("game", "load", "ii:i", c => { Pending later = c.Wait(); StartDownload(c.Text(0), page => later.Done(page)); return 0; });
```

`page` is a number here, as every result: the place where your function wrote the text into the module's memory.

It works without a thread, so also in a browser. While a call is paused:

- More calls can be paused at the same time, and they go on in any order. Each counts against `Limits.Bytes` with its registers.
- **For a module in C, C++, Rust or Zig, give each of them an instance of its own.** Such a module has one heap and one stack in its memory, and a slice can end anywhere, also in the middle of `malloc`. Four calls of one small C program by turns ended in a trap within a second.
- You may call an instance whose call waits for a C# function (`call.IsWaiting`), and `Done` often needs that, to make a text in the module's memory. Let that call end before the other goes on.
- `call.Stop()` gives it up. The memory of the module stays as it is in the middle of its work, so go on with a saved state or a new instance.
- A state cannot be saved.
- **Threads:** a `Module` can serve many at the same time; a `Store` with its instances belongs to one at a time.
- A call that the module makes through C# cannot stop in the middle, because the C# function would have to stop too. It runs to its end on the fuel of `Limits`, and `c.Wait()` in it is a trap.

**A plugin can keep many calls of its own** that go on by turns, for tasks, `async` or green threads: [docs/stacks.md](docs/stacks.md).

**A plugin can write code for itself.** With `new Joiner().AddTo(imports)` a module can hand over the bytes of a new module, which is checked like any other and shares the memory and the table of its maker. So a language that comes
as a plugin can translate its programs instead of walking through them. [samples/joins](samples/joins) has such a language in 300 lines of C: its programs run some 35 times as fast that way. The new code counts against the same
limits, it can only import what its maker exports, and the maker can let go of it.

### Modules from a server

The loader keeps downloaded modules in a folder, which has to be there. The game says which files it takes; the last good one stays until the next is written whole. `Find` gives null when there is none that the game takes, and `Keep` throws a `WasmTrap` for a file that it does not take. When a newer file is there that the game takes, `Keep` leaves that one, for the slower of two downloads may be the older one:

```csharp
var loader = new Loader(Application.persistentDataPath, (name, version, file) => Hash(file) == hashFromMyConfiguration);
Module quickjs = loader.Find("quickjs", 3) ?? loader.Keep("quickjs", 3, await Download("quickjs.wasm"));
```

A module that `Keep` has checked is not checked again, which is most of the time that QuickJS takes to read. For an engine that is ready at once, keep [a started module](tools/started/README.md).
`instance.Prepare(2)` in the frames of a loading screen translates the functions before their first call. [Why there is no cache of translated code](docs/research/2026-12-26-translated-code.md).

**To take a version back,** say the highest one too: `loader.Find("quickjs", 3, 3) ?? loader.Keep("quickjs", 3, file, 3)` goes from 4 to 3. With a SHA-256 of your configuration that is not needed: the game takes no other file.

Three ways to decide which files to take:

| The game compares | It protects against | It adds |
|---|---|---|
| A SHA-256 that comes with the game's configuration over HTTPS | a file that was changed on its way, on a CDN or on the device. Not against somebody who can change your configuration | .NET's `SHA256` |
| An RSA signature, with .NET's `RSA` | also against whoever holds your servers but not your key | 294 KB zipped in a game without other cryptography, measured once in another project |
| An Ed25519 signature, with `Signature.Of(publicKey)` and `WASM_SIGNATURES` | the same. No expert has checked this code yet | see below |

For the third, `node tools/sign.mjs new-key key.pem` makes the key and prints its public half; `node tools/sign.mjs key.pem quickjs 3 in.wasm out.wasm` signs a module for its name and version. Keep `key.pem` out of the repository.

**A small app** leaves out garbage collection, exceptions and SIMD, and still runs plugins in Kotlin or C++: [tools/lower](tools/lower/README.md) translates them once, before you publish them.

**A module that you know when you build the game** can run 7 to 10 times faster: [tools/to-csharp](tools/to-csharp/README.md) turns its hot functions into C#, and newer versions that the game downloads are interpreted.

**Programs with a `main`** that only print and read the clock need [six lines of C#](docs/net.md#a-program-with-a-main).

**Programs with files.** `new Services { Folder = ... }` gives a program one folder, with a limit for what it may fill. A [plugin of 4 KB](plugins/wasi/README.md) makes the interface WASI of it, which programs in Rust, C and Go expect; the game can download it too.
[samples/files](samples/files) keeps high scores that way.

**Ready programs from npm.** SQLite, HarfBuzz, Yoga, Rapier, Box2D, Recast and others run as they were published, with 30 to 200 lines of C# each that you can copy: [docs/ready-programs.md](docs/ready-programs.md). [samples/sqlite](samples/sqlite/README.md) is a database that a game saves as one file.

**Components.** With the define `WASM_COMPONENTS` a plugin can take and give texts, lists and records, wait for a function of the game, use WASI 0.2 or 0.3, and ask the servers that you allow: [docs/components.md](docs/components.md). That adds 59 to 98 KB to a game that has the define, and nothing to others.

**One class for every guest.** Mark a class of the game with `[Guest("game")]`, and plugins in Rust, C, C++ and Go can use it, and scripts in JavaScript, Lua and Python: [docs/guests.md](docs/guests.md). A source generator writes the code, a `.wit` file, and types for editors. That adds 16 KB for plugins, 36 for scripts or 47 for both to a game that has the define `WASM_GUESTS`, and nothing to others. [samples/one-game](samples/one-game) runs the same shop in all five languages.

**Many languages.** Rust, C, Go, Kotlin, Dart, Java, Python and others: [docs/languages.md](docs/languages.md) says which to take for a mod, how large and how fast each is, and what to do with files that have old exceptions. Some need a file of [plugins/languages](plugins/languages/README.md) beside the core. Plugins of Extism run with [plugins/extism](plugins/extism/README.md).

[samples/two-engines](samples/two-engines) gives one list of C# functions to two engines, a JavaScript engine in C# that is not public yet and QuickJS on this core, and runs the same script on both. You can read it, and not run it. `test/Use` runs Lua 5.4 and a plugin in Rust.

**A finished program runs unchanged.** `test/Verifier` takes `aprv.wasm` of [apple-purchase-receipt-verifier](https://github.com/emindeniz99/apple-purchase-receipt-verifier): 3 MB of Rust and OpenSSL that verify purchases of Apple's stores. All 764 calls of its tests give the answers of V8, byte for byte, also on a core without any optional part. Its functions stand in the layout of WIT, and the C# class that talks to it has some 50 lines.

## What a thread needs

The engine takes at most so much of the thread's own stack with its usual limits, in KB; the C# functions of your game come on top. An iPhone gives its main thread 1 MB and others 512 KB, Android some 8 MB. An overflow ends the app, and no `catch` sees it.

| | IL2CPP | IL2CPP without optimization | Mono |
|---|---:|---:|---:|
| Read a file, run it, save it, however deep its functions go | 25 | 45 | 10 |
| A module and C# that call each other, 250 times (`Limits.Nesting`), 50 without optimization | 170 to 290 | 260 to 450 | 250 to 490 |
| Modules as C# (`Limits.NativeStack`, 512 KB) | 512 | interpreted there | up to an exception, which becomes a trap |

Without optimization means Unity's C++ configuration Debug and Xcode's scheme Debug. The engine finds that out at its start. Two stores that call each other need twice as much. [How it was measured](docs/research/2026-12-26-attacks-around.md#fifth-round)

## What it runs, and what each part adds

WebAssembly 3.0 without its text format, and two proposals: pages of 1 byte and `memory.discard`. No threads; `WASM_ATOMICS` adds the instructions that programs for threads need to [run on one](docs/atomics.md). With the define `WASM_PROPOSALS` it also has the compact import section, wide arithmetic and `func.new` of the JIT interface, which can still change. A plain build has every part; a define takes one out. A module that needs a part which is not there ends in an error that names the define.

What it adds to the download of a game, in KB, zipped, less the same game with empty classes.

| ARM64, `-Os`, as small Android builds have it | Minimal, Unity's default | High |
|---|---:|---:|
| The core alone, as sources | 63 | 54 |
| The same with the validator | 68 | 62 |
| Tiny: the package for modules from a server | 130 | 122 |
| Full: the package with all of WebAssembly 3.0 | 200 | 194 |

The largest parts that a game can leave out: Services (25 KB), Typed references (24 KB), Unity components (21 KB), Objects (19 KB), SIMD (12 KB), Validator (12 KB).
[docs/features.md](docs/features.md) has each feature with its state, its bytes and its tests, [docs/sizes.md](docs/sizes.md) each tick.
SIMD is there for modules that need it: loops with it take about as long as without.

Without the validator a wrong module is as harmless as with it, but it fails later or gives a wrong result. Take it out when you only run modules that you checked yourself. `Loader.Validate = false` skips it for a file that the loader checked when it came: QuickJS is read in 0.7 ms then instead of 8.

[docs/decisions.md](docs/decisions.md) has what is decided, why, and what is open. [docs/how-it-works.md](docs/how-it-works.md) is the code explained, for whoever wants to check it.

## Work on it

[CONTRIBUTING.md](CONTRIBUTING.md) says what you need and how to test. [CHANGELOG.md](CHANGELOG.md) will have the versions.

MIT licence. [Code and files of others](THIRD-PARTY-NOTICES.md).
