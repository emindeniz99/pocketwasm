# What it costs, and all pages

PocketWasm runs small scripts inside your Unity game, and your server can send new ones to the game that players already have. There are two ways to write an event or a rule:

- **If you write code:** write a script as text, in TypeScript or another language, and your server sends it. [Your first script](../unity/first-script.md)
- **If you plan events:** fill in the forms of the event panel, a page in your browser, and it makes the file for your server. [From an idea to a phone](../tools/scripts/docs/idea-to-phone.md)

**What runs them** is an engine for WebAssembly, in plain C# that Unity compiles with your game, so there is nothing to build for each platform. An app from the App Store may not make machine code while it runs, and this engine never does.

**A plugin** is the other thing that it runs: a file that ends in `.wasm`, which compilers of Rust, C#, C, Kotlin and [other languages](languages.md) make. It is the same file for every phone and computer. These pages also call it a module.

## What it costs

| | |
|---|---|
| **Download** | adds 68 to 74 KB to a game's download with its validator, 248 to 254 KB with every part. The validator looks at each file before it runs. [Each part](#what-it-runs-and-what-each-part-adds). A script engine is a file beside it that a server can give, zipped 300 KB for JavaScript and 108 for Lua |
| **Speed** | it interprets, so it is for events, rules and small work, not for heavy work in each frame. The plugin of the sample *Orbit*, which moves a cube, takes 0.035 ms of a frame on a Moto G Play 2024. A program in C takes 1.6 times as long as on [wasm3](https://github.com/wasm3/wasm3), an interpreter in C, and a script in QuickJS 1.3 times. [Numbers](research/2026-12-27-speed.md) |
| **Risk** | begun on 2026-12-25. There is no release, and no finished game uses it. [Versions 0.x can break your C#](new-version.md#what-a-version-may-change), and not the plugins on your server. It ran on one Android phone, one iPad, for two minutes on an iPhone, and in browsers. It passes all official tests of WebAssembly 3.0 that are about the binary format, 64,201 of them. Saving, calls that wait and the loader were [checked in every order of events](../proof/README.md). Nobody from outside has attacked it yet: [SECURITY.md](../SECURITY.md) |
| **Money** | none, MIT licence |

**Take something else** when your program may make machine code, on a server or a PC: [Wasmtime](https://wasmtime.dev) is many times as fast. For a mini game with a screen of its own, take [the web view of the phone](phones-engine.md). Is Lua the main thing in your game? [Lua engines compared](lua.md). There are [two more engines in C#](research/2026-12-26-speed.md#what-each-adds-to-a-game), larger and mostly slower.

## See it in a minute

You need the [.NET SDK 10](https://dotnet.microsoft.com/download) and no Unity:

```sh
git clone https://github.com/emindeniz99/pocketwasm
```

```sh run
dotnet run -c Release --project pocketwasm/samples/try
```

A plugin in C fills a chest, a script in JavaScript asks the player and sells a potion, an event of 513 bytes chooses an offer for three players, and the engine stops a plugin that never ends:

```
2. The same plugin never ends
   Limit: out of fuel: more steps than Limits.Fuel. An endless loop?
   The game goes on after 12 ms: you choose how many steps a call may take
```

[Its code](../samples/try/Program.cs) is short.

## How to start

| You want | Read |
|---|---|
| in Unity, in the latest version of each line, 2021.3, 2022.3, 6000.0 and later: the package, one command | [Install](../unity/README.md#install) |
| in Unity: rules as text in TypeScript, JavaScript or Lua, no compiler | [Your first script](../unity/first-script.md) |
| in Unity: a whole game as a script, which you change while it plays | [Games made of scripts](../unity/script-games.md) |
| in Unity: new windows from your server after the release | [Windows from a server](../unity/windows.md) |
| in Unity: a plugin in C or Rust | [Your first plugin](../unity/first-plugin.md) |
| events for players, made by a designer | [From an idea to a phone](../tools/scripts/docs/idea-to-phone.md) |
| a .NET program or a server | [In a .NET program or server](net.md) |

## All pages

| You want | Read |
|---|---|
| **your code in the game** | |
| scripts as text, also from players | [Scripts as text](scripts.md), [scripts in full](script-host.md) |
| scripts that send messages to other players | [A game with several players](several-players.md) |
| a plugin with a connection of its own, over TCP or UDP | [A connection of a plugin's own](sockets.md) |
| the same rule in each language, and what each adds | [Your language](languages.md) |
| to write a plugin in Rust for a game that others make | [A plugin without the game](rust-plugin.md) |
| to run a whole program with a `main` | [In .NET](net.md#a-program-with-a-main), [in Unity](../unity/README.md#use), [with files](../unity/settings.md#files-of-a-program) |
| SQLite, HarfBuzz, Rapier in 2D and others, ready from npm | [Ready programs](ready-programs.md) |
| a component, a `.wasm` file whose functions take texts and lists | [Components](components.md), [35 that others published](ready-components.md) |
| a plugin of Extism | [plugins/extism](../plugins/extism/README.md) |
| to try one plugin or script in the terminal, without a game | [tools/run](../tools/run/README.md) |
| to make the page on which others try it in a browser | [tools/page](../tools/page/README.md) |
| to let an AI agent write plugins, scripts or the C# | [For an AI agent](for-agents.md) |
| **the game around it** | |
| the three words Module, Store and Instance, in two minutes | [Module, Store, Instance](module-store-instance.md) |
| types, errors, long calls, saved states, the stack of a thread | [How to use it](use.md) |
| <a id="modules-from-a-server"></a>modules from a server, kept and signed | [In Unity](../unity/server.md), [in C#](use.md#modules-from-a-server) |
| a new version of a plugin, of your app or of this package | [A new version](new-version.md) |
| the smallest app, and the rest from a server | [The smallest app](../unity/settings.md#the-smallest-app) |
| to ship it in a live game: a switch, 1 percent first, reports, check lists | [A live game](live-game.md) |
| to check on a server that is not .NET what a player did | [In Java](../samples/server/java/README.md), [a Worker of Cloudflare](../samples/server/worker/README.md) |
| to repair a function of C# in an app that is in the store | [Repair a function](repairs.md) |
| to know why it runs in the editor and fails on a phone | [On the phone](../unity/first-plugin.md#it-runs-in-the-editor-and-fails-on-the-phone) |
| **before you decide** | |
| to know what a plugin of others can do, and what stays your work | [Plugins of others](plugins-of-others.md) |
| to know what the stores allow | [The rules of the stores](app-stores.md) |
| to know whether it is safe enough for a product | [A day for security](security-check.md) |
| to know what comes next | [Roadmap](roadmap.md) |
| to know which faults we found in the software of others | [Faults of others](faults-of-others.md) |
| to know what is decided and why, and how the code works | [Decisions](decisions.md), [how it works](how-it-works.md), [all that was measured and tried](research/README.md) |

## Two parts that are off at first

- **One class for every guest:** plugins in Rust, C, C++, C#, Go and Kotlin, and scripts in TypeScript, JavaScript, Lua and Python, use the same class of your game, marked with `[Guest("game")]`: [One class for every guest](guests.md). The define `WASM_GUESTS` adds 24 KB for plugins, 36 for scripts or 58 for both, and nothing to other games.
- **Components** take texts, lists and records: [docs/components.md](components.md). [Publish one](publish-component.md) as an ordinary module with one command. [35 that others published](ready-components.md) run. The define `WASM_COMPONENTS` adds 72 to 104 KB to a game that has the define, and nothing to others.

**Tools for your computer:** [tools/to-csharp](../tools/to-csharp/README.md) makes C# of a module that you know when you build the game. Script engines are always interpreted: whoever needs Lua in each frame at full speed is better off with [the fork of MoonSharp or xLua-NG](lua.md). [tools/started](../tools/started/README.md) does the start of a script engine ahead. [tools/lower](../tools/lower/README.md) changes plugins in Kotlin or C++ so that they run in a small app. [tools/scripts](../tools/scripts/README.md) makes modules of TypeScript.

## What it runs, and what each part adds

WebAssembly 3.0 without its text format, and two proposals: pages of 1 byte and `memory.discard`. No threads; `WASM_ATOMICS` adds the instructions that programs for threads need to [run on one](atomics.md). With the define `WASM_PROPOSALS` it also has three that can still change. A plain build has every part; a define takes one out. A module that needs a part which is not there ends in an error that names the define.

What it adds to the download of a game, in KB, zipped, less the same game with empty classes.

| ARM64, `-Os`, as small Android builds have it | Minimal, Unity's default | High |
|---|---:|---:|
| The core alone, as sources | 70 | 62 |
| The same with the validator | 74 | 68 |
| Tiny: the package for modules from a server | 181 | 176 |
| Full: the package with all of WebAssembly 3.0 | 254 | 248 |

The largest parts that a game can leave out: Unity components (42 KB), Services (42 KB), Pausing (39 KB), Modules from a server (33 KB), Requests of modules (26 KB), Typed references (24 KB).
[docs/features.md](features.md) has each feature with its state, its bytes and its tests, [docs/sizes.md](sizes.md) each tick.
A game that asks no server at all saves another 550 to 620 KB without the tick *Modules from a server*: that is Unity's own code for the network.
SIMD is there for modules that need it: a loop built with it took 1 to 2.1 times as long as the same loop without.
