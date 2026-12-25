# csharp-wasm-core

A small WebAssembly engine in safe C#, for Unity and .NET. A game ships this core and can download the rest as `.wasm` files: QuickJS, Lua, a plugin in Rust or C.

**It is new and unfinished.** The work began on 2026-12-25. "csharp-wasm-core" and "WasmCore" are working names, and nothing is published.

## Why

- **The download.** Script engines in C# add 0.7 MB and more to a game. This core should add well below 0.1 MB, and a script engine then comes as a file when the game needs it.
- **iPhones.** An app may not make machine code while it runs, and native plugins have to be built for each device. This core is C# that Unity compiles with the game: no native code, no `unsafe`, no reflection.
- **Strangers' code.** A module reaches its own memory and the functions that you give it. Time, memory and stack have limits.
- **Existing engines are larger.** In a Unity game [WaaS](https://github.com/ruccho/WaaS) 0.5.0 adds 1.08 MB and [WACS](https://github.com/kelnishi/WACS) 0.18.1 adds 1.94 MB, because they carry the whole standard.
  [How that was measured](../csharp-js-engine/docs/research/2026-12-25-small-core-download-the-rest.md).

It interprets, so it is slow: a script in QuickJS on this core takes some dozens of times as long as in [csharp-js-engine](../csharp-js-engine). Use it for events, rules and plugins, not for work in each frame.

## Use

```csharp
using WasmCore;

var imports = new Imports().Add("game", "say", "ii:", c => { Console.WriteLine(c.Text(0)); return 0; });
var instance = new Instance(new Module(File.ReadAllBytes("plugin.wasm")), imports);
long sum = instance.Call("add", 2, 3);
```

A wrong or hostile module ends in a `WasmTrap`; its `Kind` says why.

## What it runs

WebAssembly 2.0, without its text format. The rest is in parts that you tick when you build:

| Part | Define | State |
|---|---|---|
| Validator: refuses wrong modules before they run | on; `WASM_NO_VALIDATOR` takes it out | done |
| 128-bit SIMD | `WASM_SIMD` | done |
| The relaxed operations of SIMD; needs the line above | `WASM_RELAXED_SIMD` | done |
| Exceptions, as version 3.0 has them | `WASM_EXCEPTIONS` | done |
| Tail calls | `WASM_TAIL_CALLS` | done |
| Typed references to functions | `WASM_FUNCTION_REFERENCES` | done |
| Garbage collection: structures, arrays, casts. Needs the line above; [how objects live](docs/objects.md) | `WASM_GC` | done, except in saved states |
| WASI preview 1 | `WASM_WASI` | to do |

It leaves out threads, 64-bit memory and several memories. [PLAN.md](PLAN.md) has the steps and their state.

## Work on it

```sh
test/Spec/run.sh 3.0     # the official tests; the first time it downloads them
bench/size.sh            # what the core adds to a Unity game
```

You need the .NET SDK 10, Python 3, git and [wasm-tools](https://github.com/bytecodealliance/wasm-tools); for `bench` also clang, lld, ninja and llvm. Read [AGENTS.md](AGENTS.md) first.

`python3 tools/rename.py NAME FOLDER` gives the project another name everywhere.
