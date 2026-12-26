# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `0930b66de77ac6e2`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 199689 | 194122 |
| **Tiny**, for modules from a server | `TINY` | 129856 | 122106 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9748 | 11617 |
| SIMD | `WASM_NO_SIMD` | 10415 | 11678 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 78 | 545 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3306 | 5383 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 147 | 457 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24189 | 24276 |
| Objects | `WASM_NO_GC` | 18783 | 19297 |
| Other memories | `WASM_NO_MEMORIES` | 1724 | 1900 |
| Memory in pieces | `WASM_NO_PIECES` | 1563 | 2285 |
| WASI | `WASM_NO_WASI` | 3419 | 4902 |
| Saved states | `WASM_NO_SNAPSHOTS` | 5822 | 7144 |
| Saved starts | `WASM_NO_SAVED_START` | 1834 | 2268 |
| Pausing | `WASM_NO_PAUSE` | 5578 | 5576 |
| Stacks | `WASM_NO_STACKS` | 5799 | 7790 |
| Joining | `WASM_NO_JOIN` | 4221 | 6041 |
| Services | `WASM_NO_SERVICES` | 24262 | 25094 |
| Calls of a trap | `WASM_NO_TRACES` | 3617 | 3770 |
| Unity components | `WASM_NO_BEHAVIOUR` | 18428 | 21146 |
| Modules from a server | `WASM_NO_URL` | 3271 | 3592 |
| Kept modules | `WASM_NO_LOADER` | 3260 | 3730 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 8200 | 7890 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 25793 | 24228 |
| Async in components | `WASM_NO_ASYNC` | 20880 | 19567 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 4017 | 2639 |
| Signed modules | `WASM_SIGNATURES` | 5969 | 8806 |
| One class for all guests | `WASM_GUESTS` | 39017 | 35564 |
| Component Model | `WASM_COMPONENTS` | 98134 | 91398 |
| Proposals that can still change | `WASM_PROPOSALS` | 3817 | 3279 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7145 | 3046 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 5195 | 4767 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7650 | 2108 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 2075 | 863 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63031 | 54270 |
| The same with the validator | | 68152 | 61576 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
