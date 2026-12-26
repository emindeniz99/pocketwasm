# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `332589109acac8f1`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 199645 | 194589 |
| **Tiny**, for modules from a server | `TINY` | 130386 | 122601 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 10179 | 12189 |
| SIMD | `WASM_NO_SIMD` | 11163 | 11751 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 737 | 787 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3990 | 5273 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 322 | 533 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24276 | 24188 |
| Objects | `WASM_NO_GC` | 19521 | 19198 |
| Other memories | `WASM_NO_MEMORIES` | 1945 | 2254 |
| Memory in pieces | `WASM_NO_PIECES` | 1657 | 2396 |
| WASI | `WASM_NO_WASI` | 3956 | 4814 |
| Saved states | `WASM_NO_SNAPSHOTS` | 5779 | 7615 |
| Saved starts | `WASM_NO_SAVED_START` | 2316 | 2385 |
| Pausing | `WASM_NO_PAUSE` | 5939 | 10838 |
| Stacks | `WASM_NO_STACKS` | 6662 | 8372 |
| Joining | `WASM_NO_JOIN` | 4363 | 6289 |
| Services | `WASM_NO_SERVICES` | 24856 | 24674 |
| Calls of a trap | `WASM_NO_TRACES` | 3638 | 3962 |
| Modules from a server | `WASM_NO_URL` | 3188 | 3921 |
| Kept modules | `WASM_NO_LOADER` | 3436 | 4338 |
| Async in components | `WASM_NO_ASYNC` | 20315 | 20434 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3298 | 2559 |
| Signed modules | `WASM_SIGNATURES` | 5629 | 8844 |
| Component Model | `WASM_COMPONENTS` | 96702 | 91355 |
| Proposals that can still change | `WASM_PROPOSALS` | 3599 | 2774 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4247 | 4546 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7584 | 1712 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 2196 | 824 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 64302 | 54616 |
| The same with the validator | | 69380 | 61786 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
