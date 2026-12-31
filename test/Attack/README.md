# Attacks

Tests of the core by somebody who did not write it. The question of each: does a module end in a `WasmTrap` within its limits, and does it compute what V8 computes?

| Script | What it does |
|---|---|
| `misbehave.sh` | Hand-made modules, each against one promise: C# functions, WASI, limits, time, memory, snapshots, many instances; and ways around repaired faults |
| `PAUSE=1` | Before `smith.sh` or `compare.sh`: each call in slices, with collections and other calls between, and results that come later |
| `torture.sh c\|more\|cpp` | GCC's own tests that run, C and C++ with exceptions |
| `csmith.sh COUNT SEED` | Random C programs |
| `libraries.sh` | Lua and its tests, SQLite with its fuzz databases and speedtest1, zlib, PCRE2 and its tests |
| `rust.sh` | The tests of ten Rust libraries, among them `regex`, `hashbrown` and `num-bigint` |
| `smith.sh COUNT SEED` | Modules of wasm-smith; and save, continue, little fuel and threads on the same modules |
| `damage.sh COUNT SEED` | Damaged modules: the validator's verdict against V8's, beside a neighbour that must not change |
| `objects.sh` | Garbage collection and typed references by hand: objects that go from one module to another, the collector against a model in C# |
| `objects.sh`, second part | What a reading of the source line by line put into question: `Lines.cs` |
| `compiled.sh`, `bulk.sh` | Modules that `tools/to-csharp` writes as C#: by hand, and wasm-smith and programs against V8. `tocsharp.sh` builds such a program |
| `guarded.py` | No attack: a list of each copy with the array code of .NET, which a build for WebGL may run without checks. A new one stops the tests until somebody has looked at it |
| `casts.sh COUNT SEED` | Code full of casts and jumps that depend on types, against V8. With the cast of 2026-12-25 left out again it finds 34 differences in 4,500 modules |
| `KIND=memories ./smith.sh` | With several memories and addresses of 64 bits |
| `vectors.mjs FILE`, then `attack vectors FILE` | Each operation on vectors, on values at the edges, against V8 |
| `plugins/wasi/build.sh FILE`, then `attack plugin FILE` | The plugin for WASI: 400,000 calls with numbers at random |
| `attack inside FILE` | With `TICKS="WASM_SIGNATURES;WASM_PROPOSALS"`: `func.new` makes the functions of the modules of `smith.sh` anew; FILE is one of its `.v8` files |
| `endure.py MINUTES SEED` | Everything random, for hours: each maker of modules, in every way to run the core, with each set of ticks in turn, against V8 and wasmtime. A new run needs a new SEED. It goes on where it stopped when it gets the same folder |
| `refs.py`, `loops.py` | Makers for what the others hardly reach: calls through typed references and arrays from segments; and every operation on vectors, arithmetic with 128 bits and all kinds of memories, in loops |
| `attack beside FILE` | Six modules in one store, each with a paused call; they go on in any order and must give what each gave alone. FILE: see `attack inside` |
| `stacks.sh` | `Stacks` and paused calls in any order: 1,000 stacks and 3,000 paused calls at a time against what each gives alone, with objects, exceptions, tail calls and memories that grow; misuse, limits, the price of many |
| `referee/` | The modules of `smith.sh` in wasmtime, in the format of `smith.mjs`: a second judge, and the only one for the proposals that V8 does not have |
| `proven.sh COUNT SEED` | Modules of WebAssembly 1.0 in an interpreter that is proven itself, which Isabelle writes out of its proof, in V8 and in the core. `standard.sh` asks the interpreter that belongs to the standard, version 2.0 |
| `landings.sh COUNT SEED FILE...` | Whether each jump of the translated code lands where an instruction begins, for every function of the modules and files; and eight faults that it has to find |
| `hurt.py COUNT SEED` | Ten million damaged modules of all makers: each ends in a trap or a result, within two seconds. Takes about 25 minutes |
| `reached.py` | What random modules really reach: how often each instruction ran, which types came up, which ends |
| `ticks.sh COUNT` | Builds with fewer parts |
| `signatures.sh SEED COUNT` | Ed25519 against vectors of others, OpenSSL and a second checker; the loader's own section |

`KIND=objects` gives `smith.sh` and `damage.sh` modules with garbage collection.

Run `build.sh` first. It takes the core of another checkout with `CORE=FOLDER`, fewer parts with `TICKS="WASM_NO_GC;WASM_NO_SIMD;..."`, and prints the folder for `BIN=`. `il2cpp.sh` does the same with Unity's il2cpp and prints the folder for `APP=`; `OPT=-Os` and `ARCH=arm64` choose how.

`known.txt` names each fault that stands, with its file, line and cause. Repair one and its test says so: take the line out then.

You need the SDK of .NET 10, Node 22, cargo with the target `wasm32-wasip1`, wasm-tools and csmith. The scripts bring the C compiler and all sources into `~/.cache/pocketwasm-tests/attack`.
