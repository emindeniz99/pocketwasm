# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `214c4c5c3c1169f5`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 182056 | 177325 |
| **Tiny**, for modules from a server | `TINY` | 116939 | 106420 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 8903 | 9905 |
| SIMD | `WASM_NO_SIMD` | 9452 | 9696 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 186 | 74 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4255 | 5737 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 81 | 81 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23273 | 24575 |
| Objects | `WASM_NO_GC` | 15402 | 17216 |
| Other memories | `WASM_NO_MEMORIES` | 1906 | 1618 |
| Memory in pieces | `WASM_NO_PIECES` | 1666 | 1749 |
| WASI | `WASM_NO_WASI` | 4666 | 5384 |
| Saved states | `WASM_NO_SNAPSHOTS` | 4975 | 6832 |
| Saved starts | `WASM_NO_SAVED_START` | 1868 | 2319 |
| Pausing | `WASM_NO_PAUSE` | 6129 | 8047 |
| Stacks | `WASM_NO_STACKS` | 6493 | 7328 |
| Joining | `WASM_NO_JOIN` | 3707 | 6255 |
| Services | `WASM_NO_SERVICES` | 7564 | 8795 |
| Calls of a trap | `WASM_NO_TRACES` | 4649 | 3644 |
| Modules from a server | `WASM_NO_URL` | 2783 | 4158 |
| Kept modules | `WASM_NO_LOADER` | 4226 | 3306 |
| Async in components | `WASM_NO_ASYNC` | 23241 | 19435 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 6145 | 3734 |
| Signed modules | `WASM_SIGNATURES` | 10872 | 13201 |
| Component Model | `WASM_COMPONENTS` | 99872 | 94266 |
| Proposals that can still change | `WASM_PROPOSALS` | 7344 | 5799 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 9177 | 7246 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 11077 | 4706 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 1408 | 1536 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63575 | 53789 |
| The same with the validator | | 68596 | 61431 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
