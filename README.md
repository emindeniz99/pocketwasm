# PocketWasm

**New events, rules and plugins for a game that players have already.** The game downloads a small file and runs it, on iPhones too, without a new version of the app.

**[Try it in your browser](https://emindeniz99.github.io/pocketwasm/):** run a script, stop an endless loop, or [change the rules of a game while you play it](https://emindeniz99.github.io/pocketwasm/game/).

Such a file is a program in WebAssembly and ends in `.wasm`. Compilers of Rust, C, TypeScript, Kotlin and other languages make it, and it is the same file for every phone and computer. Something in the game has to run it: an engine. This is one, in plain C#, for Unity and .NET. These pages call the file a module, or a plugin.

## What you gain

- **You change the game while it is in the store.** An offer, a wheel of fortune, a rule, a mission: players get it without an update of the app. Read [what the stores allow](#the-rules-of-the-stores) first.
- **A mistake stays small.** The file sees its own memory and the functions that you give it, nothing else. It runs with limits for time and memory, so an endless loop ends in an error and the game goes on.
- **You choose the language.** [Scripts as text](docs/scripts.md) in JavaScript, Lua or Python, or plugins in Rust, C, C++, Go and Kotlin. All of them use [one class of your game](docs/guests.md). A designer makes events [in a page with forms](tools/scripts/docs/idea-to-phone.md), without code.
- **Nothing to build for each platform.** It is C# that Unity compiles with your game. An app from the App Store may not make machine code while it runs, and this engine never does.

## What it costs

| | |
|---|---|
| **Download** | adds 67 to 73 KB to a game's download with its validator, 243 to 251 KB with every part. The validator looks at each file before it runs. [Each part](#what-it-runs-and-what-each-part-adds). A script engine is a file beside it that a server can give, zipped 300 KB for JavaScript and 108 for Lua |
| **Speed** | it interprets, so it is for events, rules and small work, not for heavy work in each frame. The plugin of the sample *Orbit*, which moves a cube, takes 0.035 ms of a frame on a Moto G Play 2024. A program in C takes 1.6 times as long as on [wasm3](https://github.com/wasm3/wasm3), an interpreter in C, and a script in QuickJS 1.3 times. [Numbers](docs/research/2026-12-27-speed.md) |
| **Risk** | begun on 2026-12-25. There is no release, and no finished game uses it. [Versions 0.x can break your C#](docs/new-version.md#what-a-version-may-change), and not the plugins on your server. It ran on one Android phone, one iPad, for two minutes on an iPhone, and in browsers. It passes all official tests of WebAssembly 3.0 that are about the binary format, 64,201 of them. Saving, calls that wait and the loader were [checked in every order of events](proof/README.md). Nobody from outside has attacked it yet: [SECURITY.md](SECURITY.md) |
| **Money** | none, MIT licence |

**Take something else** when your program may make machine code, on a server or a PC: [Wasmtime](https://wasmtime.dev) is many times as fast. For a mini game with a screen of its own, take [the web view of the phone](docs/phones-engine.md). Is Lua the main thing in your game? [Lua engines compared](docs/lua.md). There are [two more engines in C#](docs/research/2026-12-26-speed.md#what-each-adds-to-a-game), larger and mostly slower.

## How to start

**See it in a minute.** You need the [.NET SDK 10](https://dotnet.microsoft.com/download) and no Unity:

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

[Its code](samples/try/Program.cs) is short. **Then your own:**

| You want | Read |
|---|---|
| in Unity, 2022.3 or 6000.0 and later: the package, one command | [Install](unity/README.md#install) |
| in Unity: rules as text in JavaScript or Lua, no compiler | [Your first script](unity/first-script.md) |
| in Unity: a whole game as a script, which you change while it plays | [Games made of scripts](unity/script-games.md) |
| in Unity: new windows from your server after the release | [Windows from a server](unity/windows.md) |
| in Unity: a plugin in C or Rust | [Your first plugin](unity/first-plugin.md) |
| events for players, made by a designer | [From an idea to a phone](tools/scripts/docs/idea-to-phone.md) |
| a .NET program or a server | [In a .NET program or server](docs/net.md) |

## The rules of the stores

Ask them before you build on downloaded modules; we are no lawyers, and no game with this engine has been through a review. As they stood on 2026-12-27:

- **Apple** lets an app download interpreted code when it does not change what the app is for, does not get around the security of the system, and opens no store for other apps ([license agreement](https://developer.apple.com/support/terms/apple-developer-program-license-agreement/), 3.3.1(B)). [Guideline 2.5.2](https://developer.apple.com/app-store/review/guidelines/#2.5.2) forbids code that "introduces or changes features or functionality of the app". As we read both, new events and rules for the same game are allowed, and another game is not.
- **Google Play** forbids downloaded machine code and `.dex` files, not what runs in an interpreter, as long as it breaks none of the other rules ([policy](https://support.google.com/googleplay/android-developer/answer/16559646)).

## All pages

| You want | Read |
|---|---|
| **your code in the game** | |
| scripts as text, also from players | [Scripts as text](docs/scripts.md), [scripts in full](docs/script-host.md) |
| the right language for plugins | [Which language](docs/languages.md) |
| to write a plugin in Rust for a game that others make | [A plugin without the game](docs/rust-plugin.md) |
| to run a whole program with a `main` | [In .NET](docs/net.md#a-program-with-a-main), [in Unity](unity/README.md#use), [with files](unity/settings.md#files-of-a-program) |
| SQLite, HarfBuzz, Rapier in 2D and others, ready from npm | [Ready programs](docs/ready-programs.md) |
| a component, a `.wasm` file whose functions take texts and lists | [Components](docs/components.md), [35 that others published](docs/ready-components.md) |
| a plugin of Extism | [plugins/extism](plugins/extism/README.md) |
| to try one plugin or script in the terminal, without a game | [tools/run](tools/run/README.md) |
| to make the page on which others try it in a browser | [tools/page](tools/page/README.md) |
| to let an AI agent write plugins, scripts or the C# | [For an AI agent](docs/for-agents.md) |
| **the game around it** | |
| the three words Module, Store and Instance, in two minutes | [Module, Store, Instance](docs/module-store-instance.md) |
| types, errors, long calls, saved states, the stack of a thread | [How to use it](docs/use.md) |
| <a id="modules-from-a-server"></a>modules from a server, kept and signed | [In Unity](unity/server.md), [in C#](docs/use.md#modules-from-a-server) |
| a new version of a plugin, of your app or of this package | [A new version](docs/new-version.md) |
| the smallest app, and the rest from a server | [The smallest app](unity/settings.md#the-smallest-app) |
| to ship it in a live game: a switch, 1 percent first, reports, check lists | [A live game](docs/live-game.md) |
| to check on a server that is not .NET what a player did | [In Java](samples/server/java/README.md), [a Worker of Cloudflare](samples/server/worker/README.md) |
| to repair a function of C# in an app that is in the store | [Repair a function](docs/repairs.md) |
| to know why it runs in the editor and fails on a phone | [On the phone](unity/first-plugin.md#it-runs-in-the-editor-and-fails-on-the-phone) |
| **before you decide** | |
| to know what a plugin of others can do, and what stays your work | [Plugins of others](docs/plugins-of-others.md) |
| to know whether it is safe enough for a product | [A day for security](docs/security-check.md) |
| to know what comes next | [Roadmap](docs/roadmap.md) |
| to know what is decided and why, and how the code works | [Decisions](docs/decisions.md), [how it works](docs/how-it-works.md), [all that was measured and tried](docs/research/README.md) |

**What two parts add,** which are off at first:

- **One class for every guest:** plugins in Rust, C, C++, Go and Kotlin, and scripts in JavaScript, Lua and Python, use the same class of your game, marked with `[Guest("game")]`: [One class for every guest](docs/guests.md). The define `WASM_GUESTS` adds 24 KB for plugins, 35 for scripts or 58 for both, and nothing to other games.
- **Components** take texts, lists and records: [docs/components.md](docs/components.md). [Publish one](docs/publish-component.md) as an ordinary module with one command. [35 that others published](docs/ready-components.md) run. The define `WASM_COMPONENTS` adds 70 to 102 KB to a game that has the define, and nothing to others.

**Tools for your computer:** [tools/to-csharp](tools/to-csharp/README.md) makes C# of a module that you know when you build the game. Script engines are always interpreted: whoever needs Lua in each frame at full speed is better off with [the fork of MoonSharp or xLua-NG](docs/lua.md). [tools/started](tools/started/README.md) does the start of a script engine ahead. [tools/lower](tools/lower/README.md) changes plugins in Kotlin or C++ so that they run in a small app. [tools/scripts](tools/scripts/README.md) makes modules of TypeScript.

## What it runs, and what each part adds

WebAssembly 3.0 without its text format, and two proposals: pages of 1 byte and `memory.discard`. No threads; `WASM_ATOMICS` adds the instructions that programs for threads need to [run on one](docs/atomics.md). With the define `WASM_PROPOSALS` it also has three that can still change. A plain build has every part; a define takes one out. A module that needs a part which is not there ends in an error that names the define.

What it adds to the download of a game, in KB, zipped, less the same game with empty classes.

| ARM64, `-Os`, as small Android builds have it | Minimal, Unity's default | High |
|---|---:|---:|
| The core alone, as sources | 70 | 62 |
| The same with the validator | 73 | 67 |
| Tiny: the package for modules from a server | 181 | 176 |
| Full: the package with all of WebAssembly 3.0 | 251 | 243 |

The largest parts that a game can leave out: Unity components (44 KB), Services (43 KB), Pausing (40 KB), Modules from a server (33 KB), Requests of modules (26 KB), Typed references (24 KB).
[docs/features.md](docs/features.md) has each feature with its state, its bytes and its tests, [docs/sizes.md](docs/sizes.md) each tick.
A game that asks no server at all saves another 550 to 620 KB without the tick *Modules from a server*: that is Unity's own code for the network.
SIMD is there for modules that need it: a loop built with it took 1 to 2.1 times as long as the same loop without.

## Work on it

[CONTRIBUTING.md](CONTRIBUTING.md) says what you need and how to test. [CHANGELOG.md](CHANGELOG.md) will have the versions.

MIT licence. [Code and files of others](THIRD-PARTY-NOTICES.md).
