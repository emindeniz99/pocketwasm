# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `145137de0c8e6680`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 200385 | 194654 |
| **Tiny**, for modules from a server | `TINY` | 130236 | 122706 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9344 | 12224 |
| SIMD | `WASM_NO_SIMD` | 9688 | 11915 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 258 | 181 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3856 | 5218 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 692 | 390 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23811 | 24320 |
| Objects | `WASM_NO_GC` | 19045 | 19546 |
| Other memories | `WASM_NO_MEMORIES` | 1913 | 2034 |
| Memory in pieces | `WASM_NO_PIECES` | 1700 | 1813 |
| WASI | `WASM_NO_WASI` | 3739 | 4805 |
| Saved states | `WASM_NO_SNAPSHOTS` | 5087 | 7483 |
| Saved starts | `WASM_NO_SAVED_START` | 2159 | 2865 |
| Pausing | `WASM_NO_PAUSE` | 6302 | 5903 |
| Stacks | `WASM_NO_STACKS` | 6623 | 8441 |
| Joining | `WASM_NO_JOIN` | 4810 | 5648 |
| Services | `WASM_NO_SERVICES` | 23654 | 24605 |
| Calls of a trap | `WASM_NO_TRACES` | 4002 | 3985 |
| Unity components | `WASM_NO_BEHAVIOUR` | 17288 | 21434 |
| Modules from a server | `WASM_NO_URL` | 3383 | 3521 |
| Kept modules | `WASM_NO_LOADER` | 3575 | 3291 |
| Async in components | `WASM_NO_ASYNC` | 21350 | 19675 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3477 | 2484 |
| The browser's engine | `WASM_BROWSER` | 615 | 220 |
| Signed modules | `WASM_SIGNATURES` | 6253 | 8445 |
| Component Model | `WASM_COMPONENTS` | 99288 | 92508 |
| Proposals that can still change | `WASM_PROPOSALS` | 4135 | 3171 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4644 | 4391 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 8159 | 2116 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 3903 | 1163 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63831 | 54859 |
| The same with the validator | | 68771 | 61518 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
