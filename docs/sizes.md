# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `9b7014262760a186`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 195668 | 189168 |
| **Tiny**, for modules from a server | `TINY` | 126539 | 117723 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 13808 | 13885 |
| SIMD | `WASM_NO_SIMD` | 12934 | 13069 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1559 | 736 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4921 | 6454 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 934 | 325 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24773 | 24045 |
| Objects | `WASM_NO_GC` | 19174 | 18146 |
| Other memories | `WASM_NO_MEMORIES` | 2876 | 2891 |
| Memory in pieces | `WASM_NO_PIECES` | 2553 | 2356 |
| WASI | `WASM_NO_WASI` | 7102 | 5574 |
| Saved states | `WASM_NO_SNAPSHOTS` | 8972 | 9645 |
| Saved starts | `WASM_NO_SAVED_START` | 3419 | 3256 |
| Pausing | `WASM_NO_PAUSE` | 12001 | 10924 |
| Stacks | `WASM_NO_STACKS` | 3756 | 5672 |
| Joining | `WASM_NO_JOIN` | 5351 | 8196 |
| Services | `WASM_NO_SERVICES` | 26389 | 25317 |
| Calls of a trap | `WASM_NO_TRACES` | 6620 | 6464 |
| Modules from a server | `WASM_NO_URL` | 4305 | 5145 |
| Kept modules | `WASM_NO_LOADER` | 5357 | 4911 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 8200 | 7890 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 25793 | 24228 |
| Async in components | `WASM_NO_ASYNC` | 22081 | 22490 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 2961 | 3273 |
| Signed modules | `WASM_SIGNATURES` | 5983 | 8595 |
| One class for all guests | `WASM_GUESTS` | 39017 | 35564 |
| Component Model | `WASM_COMPONENTS` | 94476 | 91912 |
| Proposals that can still change | `WASM_PROPOSALS` | 2857 | 3805 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7145 | 3046 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 1037 | 683 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 62072 | 52812 |
| The same with the validator | | 68676 | 59367 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
