# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `f5bc0187a502d537`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 184304 | 179024 |
| **Tiny**, for modules from a server | `TINY` | 116711 | 107884 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9881 | 11062 |
| SIMD | `WASM_NO_SIMD` | 9451 | 10127 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 718 | 1283 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4904 | 5705 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 147 | 1330 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23597 | 25219 |
| Objects | `WASM_NO_GC` | 16064 | 17436 |
| Other memories | `WASM_NO_MEMORIES` | 3137 | 2961 |
| Memory in pieces | `WASM_NO_PIECES` | 2633 | 2179 |
| WASI | `WASM_NO_WASI` | 5207 | 6826 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6693 | 7760 |
| Saved starts | `WASM_NO_SAVED_START` | 3327 | 2874 |
| Pausing | `WASM_NO_PAUSE` | 7482 | 7558 |
| Stacks | `WASM_NO_STACKS` | 7771 | 7990 |
| Joining | `WASM_NO_JOIN` | 5542 | 6543 |
| Services | `WASM_NO_SERVICES` | 7912 | 9117 |
| Calls of a trap | `WASM_NO_TRACES` | 5963 | 5317 |
| Unity components | `WASM_NO_BEHAVIOUR` | 14388 | 20218 |
| Modules from a server | `WASM_NO_URL` | 4064 | 5192 |
| Kept modules | `WASM_NO_LOADER` | 4843 | 4770 |
| Async in components | `WASM_NO_ASYNC` | 23286 | 19896 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 5559 | 3099 |
| Signed modules | `WASM_SIGNATURES` | 9296 | 11284 |
| Component Model | `WASM_COMPONENTS` | 99924 | 94773 |
| Proposals that can still change | `WASM_PROPOSALS` | 6042 | 5442 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 8653 | 7064 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 10452 | 2552 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 2656 | 3061 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63831 | 54859 |
| The same with the validator | | 68771 | 61518 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
