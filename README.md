# csharp-wasm-core

A small WebAssembly engine in safe C#, for Unity and .NET. A game ships this core and can download the rest as `.wasm` files: QuickJS, Lua, a plugin in Rust or C.

**It is new.** The work began on 2026-12-25, it has not run on a phone or in Unity's editor, and nothing is published. "csharp-wasm-core" and "WasmCore" are working names.

## Why

- **The download.** Script engines in C# add 0.7 MB and more to a game. This core adds 42 to 81 KB, zipped, and a script engine then comes as a file when the game needs it.
- **iPhones.** An app may not make machine code while it runs, and native plugins have to be built for each device. This core is C# that Unity compiles with the game: no native code, no `unsafe`, no reflection.
- **Strangers' code.** A module reaches its own memory and the functions that you give it. Time, memory and stack have limits.
- **Existing engines are larger.** In a Unity game [WaaS](https://github.com/ruccho/WaaS) 0.5.0 adds 1.08 MB and [WACS](https://github.com/kelnishi/WACS) 0.18.1 adds 1.94 MB, because they carry the whole standard.
  [How that was measured](../csharp-js-engine/docs/research/2026-12-25-small-core-download-the-rest.md).

It interprets, so it is slow: a script in QuickJS on this core takes some 30 times as long as in [csharp-js-engine](../csharp-js-engine). Use it for events, rules and plugins, not for work in each frame.

## Use

```csharp
using WasmCore;

var imports = new Imports().Add("game", "say", "ii:", c => { Console.WriteLine(c.Text(0)); return 0; });
var instance = new Instance(new Module(File.ReadAllBytes("plugin.wasm")), imports);
long sum = instance.Call("add", 2, 3);
```

- **A wrong or hostile module ends in a `WasmTrap`**; its `Kind` says why. `new Store(new Limits { Fuel = ..., Bytes = ... })` says how much it may use. An exception of your own function passes through the module unchanged.
- **`"ii:"` is the type of a function**: two whole numbers of 32 bits, no result. l is 64 bits, f and d are float and double, which cross as `Bits.Of(1.5)` and `Bits.Double(x)`.
- **A place in memory** that a module gives you can be anywhere. `c.Text(0)`, `c.Bytes(0)` and `Memory.Slice` check it. When the module also chooses how much work you do, take fuel for it: `c.Spend(length)`.
- **States.** `byte[] state = instance.Save()`, then `instance.Restore(state)`, or `Instance.Continue(state, module, imports)` for a new instance that starts there. QuickJS is ready after 4 ms instead of 11 that way.
- **Saved starts.** `new SavedStart(path, version).Start(module, imports, () => new Store(), first)` does `first` once, saves the state in a file and goes on from it at the next starts. QuickJS with a library of 52 KB is ready after 5 ms instead of 173.
  A damaged file, or one of another module or version, is not used. [What a file can do and what it brings along](docs/research/2026-12-25-saved-start.md).

The loader keeps downloaded modules in a folder. The game says which files it takes; the last good one stays until the next is written whole:

```csharp
var loader = new Loader(Application.persistentDataPath, (name, version, file) => Hash(file) == hashFromMyConfiguration);
Module quickjs = loader.Find("quickjs", 3) ?? loader.Keep("quickjs", 3, await Download("quickjs.wasm"));
```

Three ways to decide:

| The game compares | It protects against | It adds |
|---|---|---|
| A SHA-256 that comes with the game's configuration over HTTPS | a file that was changed on its way, on a CDN or on the device. Not against somebody who can change your configuration | .NET's `SHA256` |
| An RSA signature, with .NET's `RSA` | also against whoever holds your servers but not your key | 294 KB zipped in a game without other cryptography, [measured](../csharp-js-engine/docs/research/2026-12-25-compilers-to-webassembly.md) by another session |
| An Ed25519 signature, with `Signature.Of(publicKey)` and `WASM_SIGNATURES` | the same. No expert has checked this code yet | about 6 KB |

For the third, `node tools/sign.mjs new-key key.pem` makes the key and prints its public half; `node tools/sign.mjs key.pem quickjs 3 in.wasm out.wasm` signs a module for its name and version. Keep `key.pem` out of the repository.

[samples/two-engines](samples/two-engines) gives one list of C# functions to two engines, [csharp-js-engine](../csharp-js-engine) and QuickJS on this core, and runs the same script on both. [samples/wasi](samples/wasi) runs one program with the WASI of the core and with a plugin of 1 KB in its place. `test/Use` runs Lua 5.4 and a plugin in Rust.

## What it runs, and what each part adds

WebAssembly 2.0, without its text format. The rest is in parts that you tick when you build. "Adds" is what a Unity game grows by, zipped: IL2CPP for ARM64 with `-Os` as Android has it, stripping High.
[How it was measured](docs/research/2026-12-25-first-version.md).

| Part | Define | Adds |
|---|---|---:|
| The core | | 42.0 KB |
| Validator: refuses wrong modules before they run | on; `WASM_NO_VALIDATOR` takes it out | 5.5 KB |
| 128-bit SIMD, without the relaxed operations | `WASM_SIMD` | 7.8 KB |
| Exceptions, as version 3.0 has them | `WASM_EXCEPTIONS` | 4.0 KB |
| Tail calls | `WASM_TAIL_CALLS` | 0.8 KB |
| WASI preview 1: arguments, clock, random, standard streams; no files, no network | `WASM_WASI` | 8.8 KB |
| Loader: a folder of modules | `WASM_LOADER` | 3 KB |
| Ed25519 signatures | `WASM_SIGNATURES` | 6 KB |
| Saving and restoring a state | none, it costs only games that call it | 3.5 KB |
| Saved starts | the same | 3.5 KB more |

Without the validator a wrong module is as harmless as with it, but it fails later or gives a wrong result. Take it out when you only run modules that you checked yourself. `Loader.Validate = false` skips it for a file that the loader checked when it came: QuickJS is read in 0.7 ms then instead of 8.

It leaves out threads, 64-bit memory, several memories and garbage collection. [PLAN.md](PLAN.md) has what is decided and what is open.

## Work on it

```sh
test/check.sh            # all tests on .NET, about a minute; the first time it downloads the official ones
test/il2cpp.sh           # the same as programs of Unity's il2cpp
test/mono.sh             # the same on Mono, as in the editor
python3 test/Faults/plant.py   # do the tests notice faults? Ten minutes
bench/size.sh            # what the core adds to a Unity game
bench/speed.sh           # and how fast it is, beside WaaS and WACS
```

You need the .NET SDK 10, Python 3, git, node, rustc with the targets `wasm32-wasip1` and `wasm32-unknown-unknown`, clang with lld, and [wasm-tools](https://github.com/bytecodealliance/wasm-tools); for `bench` and `il2cpp.sh` also ninja and llvm.
Read [AGENTS.md](AGENTS.md) first.

`python3 tools/rename.py NAME FOLDER` gives the project another name everywhere.
