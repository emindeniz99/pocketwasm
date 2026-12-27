# csharp-wasm-core

A small WebAssembly engine in safe C#, for Unity and .NET. It runs `.wasm` files, which compilers of Rust, C, TypeScript and other languages make. These pages call such a file a module, or a plugin.

**For you** if your game or server has to take new rules, events or plugins without a new version of the app, also on iPhones.

**It is not** for heavy work in each frame, because it interprets and makes no machine code. It is no script language: QuickJS or Lua run on it as modules. It is not finished: there is no release yet.

| | |
|---|---|
| **Small** | adds 69 KB to a game's download with its validator, 189 KB with every part. [Table](#what-it-runs-and-what-each-part-adds) |
| **Complete** | passes all official tests of WebAssembly 3.0 that are about the binary format, 64,201 of them, and all 1,876 of the Component Model. No threads |
| **Closed** | a module reaches its own memory and the functions that you give it. Time, memory and stack have limits. No `unsafe`, no reflection, no native code |
| **Slow** | it interprets. A program in C takes about twice as long as on [wasm3](https://github.com/wasm3/wasm3), a fast interpreter in C. [Numbers](docs/research/2026-12-26-speed.md) |
| **New** | begun on 2026-12-25. No finished game uses it, a first version ran on one Android phone, one iPad and in a browser, and names can still change |

## Begin here

To see it work first, go to [Try it](#try-it): five minutes, with .NET alone.

| You are | Read |
|---|---|
| a Unity programmer who wants one plugin in a game | [WebAssembly in Unity](unity/README.md) |
| a Unity programmer who wants the smallest app, and the rest from a server | [The smallest app](unity/settings.md#the-smallest-app) |
| somebody whose build runs in the editor and fails on a phone | [On the phone](unity/first-plugin.md#it-runs-in-the-editor-and-fails-on-the-phone) |
| somebody who saw it run and wants to know the rest of the C# | [How to use it](docs/use.md) |
| a .NET programmer, with a server perhaps | [In a .NET program or server](docs/net.md) |
| a designer, or a programmer beside one: offers, a wheel of fortune, a treasure hunt in a finished game | [From an idea to a phone](tools/scripts/docs/idea-to-phone.md) |
| somebody who wants scripts as text, in JavaScript, Lua or Python, or comes from MoonSharp or xLua | [Scripts as text](docs/scripts.md) |
| somebody with a program in Rust, C, Go or Kotlin that has a `main` | [A program with a main](docs/net.md#a-program-with-a-main) |
| somebody with a component, a `.wasm` file whose functions take texts, lists and records | [Components](docs/components.md) |
| looking for the right language for plugins | [Which language](docs/languages.md) |
| the author of a plugin in Rust, for a game that others make | [A plugin without the game](docs/rust-plugin.md) |
| somebody who decides whether it is safe enough for a product | [A day for security](docs/security-check.md) |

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

**Next:** [write that plugin yourself, in Rust](docs/net.md#a-first-plugin) or [in C, for Unity](unity/first-plugin.md).

**In Unity**, 2022.3 or 6000.0 and later, one command puts the package into your project: [Install](unity/README.md#install).

## Why

- **The download.** Script engines in C# add 0.7 MB and more to a game. With this core a script engine comes as a file, when the game needs it.
- **iPhones.** An app may not make machine code while it runs, and native plugins have to be built for each device. This core is C# that Unity compiles with the game.
- **Existing engines are larger.** In a Unity game [WaaS](https://github.com/ruccho/WaaS) 0.5.0 adds 1.08 MB and [WACS](https://github.com/kelnishi/WACS) 0.18.1 adds 1.94 MB. WACS runs scripts in QuickJS about a fifth faster than this core. [All numbers](docs/research/2026-12-26-speed.md), of one day and one machine: measure your own game.

**Modules of strangers:** nobody from outside has attacked the engine yet. [SECURITY.md](SECURITY.md) says what was tried and what counts as a hole.

## Use

[docs/use.md](docs/use.md) has each of these with its code.

- **Functions:** `"ii:"` is the type of one, and `c.Text(0)` reads a text. [Types](docs/use.md#functions-and-their-types)
- **Errors:** a wrong or hostile module ends in a `WasmTrap`, which says why and where. [Errors](docs/use.md#errors)
- **Long calls** go on over many frames, without a thread, and a C# function may give its result later. [Calls over many frames](docs/use.md#calls-over-many-frames)
- <a id="modules-from-a-server"></a>**Modules from a server:** the loader keeps them on the device and takes only those that you accept, by a hash or a signature. [Modules from a server](docs/use.md#modules-from-a-server)
- **Quick starts:** save a state and go on from it, or let [a tool](tools/started/README.md) do the start on your computer. [States and starts](docs/use.md#states-and-starts)
- <a id="what-a-thread-needs"></a>**The stack of a thread** has to have room, above all on iPhones. [What a thread needs](docs/use.md#what-a-thread-needs)

**What can run on it:**

- **Programs with a `main`** need [six lines of C#](docs/net.md#a-program-with-a-main), and those with files [two modules of 23 and 4 KB](docs/use.md#programs-with-files).
- **Scripts of players or of your team:** [QuickJS, Lua and Python as modules](docs/scripts.md), or [TypeScript that becomes a module](tools/scripts/README.md)
- **One class for every guest:** plugins in Rust, C, C++ and Go, and scripts in JavaScript, Lua and Python, use the same class of your game, marked with `[Guest("game")]`: [docs/guests.md](docs/guests.md). The define `WASM_GUESTS` adds 16 KB for plugins, 36 for scripts or 47 for both, and nothing to other games.
- **Ready programs from npm,** such as SQLite, HarfBuzz, Rapier in 2D and Recast, with 30 to 200 lines of C# that you can copy: [docs/ready-programs.md](docs/ready-programs.md).
- **Components** take texts, lists and records: [docs/components.md](docs/components.md). [Publish one](docs/publish-component.md) as an ordinary module with one command. [35 that others published](docs/ready-components.md) run. The define `WASM_COMPONENTS` adds 67 to 98 KB to a game that has the define, and nothing to others.
- **Plugins of Extism:** [plugins/extism](plugins/extism/README.md).
- **Plugins that write code for themselves,** or that keep many tasks: [how](docs/use.md#a-plugin-that-writes-code), [stacks](docs/stacks.md).

**Two tools for your computer:** [tools/to-csharp](tools/to-csharp/README.md) makes C# of a module that you know when you build the game, 7 to 10 times as fast. [tools/lower](tools/lower/README.md) changes plugins in Kotlin or C++ so that they run in a small app.

## What it runs, and what each part adds

WebAssembly 3.0 without its text format, and two proposals: pages of 1 byte and `memory.discard`. No threads; `WASM_ATOMICS` adds the instructions that programs for threads need to [run on one](docs/atomics.md). With the define `WASM_PROPOSALS` it also has the compact import section, wide arithmetic and `func.new` of the JIT interface, which can still change. A plain build has every part; a define takes one out. A module that needs a part which is not there ends in an error that names the define.

What it adds to the download of a game, in KB, zipped, less the same game with empty classes.

| ARM64, `-Os`, as small Android builds have it | Minimal, Unity's default | High |
|---|---:|---:|
| The core alone, as sources | 64 | 55 |
| The same with the validator | 69 | 61 |
| Tiny: the package for modules from a server | 119 | 110 |
| Full: the package with all of WebAssembly 3.0 | 189 | 181 |

The largest parts that a game can leave out: Typed references (26 KB), Objects (19 KB), Unity components (18 KB), SIMD (13 KB), Validator (12 KB), Services (12 KB).
[docs/features.md](docs/features.md) has each feature with its state, its bytes and its tests, [docs/sizes.md](docs/sizes.md) each tick.
SIMD is there for modules that need it: loops with it take about as long as without.

[docs/decisions.md](docs/decisions.md) has what is decided, why, and what is open. [docs/how-it-works.md](docs/how-it-works.md) is the code explained, for whoever wants to check it.

## Work on it

[CONTRIBUTING.md](CONTRIBUTING.md) says what you need and how to test. [CHANGELOG.md](CHANGELOG.md) will have the versions.

MIT licence. [Code and files of others](THIRD-PARTY-NOTICES.md).
