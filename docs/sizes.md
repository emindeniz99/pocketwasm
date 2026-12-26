# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `0a28af4c9cda621d`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 200200 | 194611 |
| **Tiny**, for modules from a server | `TINY` | 130236 | 122706 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9233 | 12777 |
| SIMD | `WASM_NO_SIMD` | 9783 | 11628 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 192 | 519 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3741 | 4930 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 21 | 593 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23854 | 24336 |
| Objects | `WASM_NO_GC` | 19093 | 19396 |
| Other memories | `WASM_NO_MEMORIES` | 2150 | 1846 |
| Memory in pieces | `WASM_NO_PIECES` | 1051 | 2138 |
| WASI | `WASM_NO_WASI` | 3872 | 5279 |
| Saved states | `WASM_NO_SNAPSHOTS` | 5256 | 7284 |
| Saved starts | `WASM_NO_SAVED_START` | 1749 | 3006 |
| Pausing | `WASM_NO_PAUSE` | 5776 | 6417 |
| Stacks | `WASM_NO_STACKS` | 6333 | 8328 |
| Joining | `WASM_NO_JOIN` | 4446 | 5849 |
| Services | `WASM_NO_SERVICES` | 23808 | 24704 |
| Calls of a trap | `WASM_NO_TRACES` | 3283 | 3733 |
| Unity components | `WASM_NO_BEHAVIOUR` | 17103 | 21391 |
| Modules from a server | `WASM_NO_URL` | 3198 | 3478 |
| Kept modules | `WASM_NO_LOADER` | 3355 | 3643 |
| Async in components | `WASM_NO_ASYNC` | 21216 | 20508 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3779 | 2263 |
| Signed modules | `WASM_SIGNATURES` | 6380 | 8886 |
| Component Model | `WASM_COMPONENTS` | 99613 | 92660 |
| Proposals that can still change | `WASM_PROPOSALS` | 4105 | 3219 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4705 | 4176 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7542 | 1850 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 3903 | 1163 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63831 | 54859 |
| The same with the validator | | 68771 | 61518 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
