# WASI as a plugin that a game downloads

2026-12-25. The question: can WASI be a module of its own that a game loads, beside the part `WASM_WASI` of the core? It works today. It does not make a game smaller, and it could if the core could join two modules around one memory.

**What came of it:** [plugins/wasi](../../plugins/wasi) is the plugin now, with files. The first one is gone from the repository. It showed that a plugin works without a change of the core, that its C# weighs more than the class `Wasi`, and that a memory from outside would change that.

The first one, `samples/wasi` until `d36738aca`, had both ways: `wasi.c`, 971 bytes as a module and 586 zipped, and `WasiPlugin.cs`, which is what C# does for it. `test/Use` asks both the same questions, among them 4,000 calls of each function with places outside of the memory, and gets the same answers, on .NET and as il2cpp code.

## How it works without a change of the core

The plugin works in the memory of the program that calls it, and imports that memory. It has no variables, no texts and no stack, so it writes only where the program told it to; `build.sh` refuses a plugin that has some. The program wants its WASI before it has a memory, and the plugin wants the memory first. So C# stands between them:
the program calls a function of C#, which makes the plugin at the first call and calls it.

## What each way costs

A game for ARM64 with `-Os`, stripping High, zipped. Times as il2cpp code for x64 with `-O3`. No phone took part.

| | in the game | to download | a call that only answers | a call that writes one byte |
|---|---:|---:|---:|---:|
| The part of the core | 9.5 KB | nothing | 49 ns | 150 ns |
| The plugin through C# | 11.0 KB | 0.6 KB | 132 ns | 295 ns |
| The plugin joined to the program, a trial | 6.7 KB | 0.6 KB | 26 ns | 165 ns |
| The same, only for a program that prints and ends | 0.9 KB | 0.6 KB | | |

A program in Rust that starts, prints and ends takes 1.18 ms with the core's part and 1.22 with the plugin.

So today the plugin is for a game whose WASI should change without a new version in the store. For size, the part of the core is better.

## What is missing in the core

One thing: **a memory from outside for a module that wants its own.** The trial has a field `Imports.Own` of type `Memory`, and an instance takes that one in the place of a new memory:

```csharp
var store = new Store();
var shared = new Memory(store, 1);
var plugin = new Instance(wasi, game.Add("env", "memory", shared), store);
var program = new Instance(module, new Imports { Own = shared }.Add("wasi_snapshot_preview1", plugin), store);
```

Then the program calls the plugin as it calls its own functions, without C# in between. In the trial that took four lines. A real one has to do more: respect the largest size that the module says, refuse a memory that is already in use or too large, and have a rule for saved states, because both instances would save the same memory.
It is not in the core, because that is a decision about its API.

Two ways need nothing new. A program that is linked with `--import-memory` can be joined today; the usual tools for Rust and C make programs with a memory of their own. And `wasm-merge` of Binaryen makes one module of both on the machine that builds it.
