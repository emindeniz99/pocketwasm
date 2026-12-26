# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `77028618bc496ce7`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 184137 | 178253 |
| **Tiny**, for modules from a server | `TINY` | 116649 | 107041 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 10304 | 10396 |
| SIMD | `WASM_NO_SIMD` | 9999 | 9574 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 2154 | 897 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 5772 | 5707 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 1536 | 1113 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24767 | 24455 |
| Objects | `WASM_NO_GC` | 16946 | 17676 |
| Other memories | `WASM_NO_MEMORIES` | 3675 | 2691 |
| Memory in pieces | `WASM_NO_PIECES` | 2022 | 1698 |
| WASI | `WASM_NO_WASI` | 5960 | 6057 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6627 | 7420 |
| Saved starts | `WASM_NO_SAVED_START` | 3658 | 2022 |
| Pausing | `WASM_NO_PAUSE` | 7317 | 6728 |
| Stacks | `WASM_NO_STACKS` | 7918 | 7246 |
| Joining | `WASM_NO_JOIN` | 6552 | 6556 |
| Services | `WASM_NO_SERVICES` | 8710 | 9225 |
| Calls of a trap | `WASM_NO_TRACES` | 5354 | 4523 |
| Unity components | `WASM_NO_BEHAVIOUR` | 14441 | 20783 |
| Modules from a server | `WASM_NO_URL` | 4196 | 4851 |
| Kept modules | `WASM_NO_LOADER` | 5154 | 3846 |
| Async in components | `WASM_NO_ASYNC` | 22248 | 18461 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 5318 | 3467 |
| Signed modules | `WASM_SIGNATURES` | 9715 | 12279 |
| Component Model | `WASM_COMPONENTS` | 97957 | 93213 |
| Proposals that can still change | `WASM_PROPOSALS` | 5918 | 5709 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 7820 | 7417 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 10261 | 3696 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 2163 | 3006 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63031 | 54270 |
| The same with the validator | | 68152 | 61576 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
