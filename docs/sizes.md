# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `2bbe9246557488ee`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 195636 | 189168 |
| **Tiny**, for modules from a server | `TINY` | 126539 | 117723 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 13819 | 13885 |
| SIMD | `WASM_NO_SIMD` | 12956 | 13069 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1542 | 736 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 5074 | 6454 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 1042 | 325 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24587 | 24045 |
| Objects | `WASM_NO_GC` | 19207 | 18146 |
| Other memories | `WASM_NO_MEMORIES` | 2704 | 2891 |
| Memory in pieces | `WASM_NO_PIECES` | 2535 | 2356 |
| WASI | `WASM_NO_WASI` | 7033 | 5574 |
| Saved states | `WASM_NO_SNAPSHOTS` | 8982 | 9645 |
| Saved starts | `WASM_NO_SAVED_START` | 3460 | 3256 |
| Pausing | `WASM_NO_PAUSE` | 12021 | 10924 |
| Stacks | `WASM_NO_STACKS` | 4058 | 5672 |
| Joining | `WASM_NO_JOIN` | 5260 | 8196 |
| Services | `WASM_NO_SERVICES` | 26415 | 25317 |
| Calls of a trap | `WASM_NO_TRACES` | 6588 | 6464 |
| Modules from a server | `WASM_NO_URL` | 4174 | 5145 |
| Kept modules | `WASM_NO_LOADER` | 5151 | 4911 |
| Async in components | `WASM_NO_ASYNC` | 22277 | 22490 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 2926 | 3273 |
| Signed modules | `WASM_SIGNATURES` | 5935 | 8595 |
| Component Model | `WASM_COMPONENTS` | 94575 | 91912 |
| Proposals that can still change | `WASM_PROPOSALS` | 3010 | 3805 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7269 | 3046 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 1037 | 683 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 62072 | 52812 |
| The same with the validator | | 68676 | 59367 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
