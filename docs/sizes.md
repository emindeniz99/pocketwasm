# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `35c45347dffc1285`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 199667 | 194103 |
| **Tiny**, for modules from a server | `TINY` | 130183 | 121243 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 11029 | 11700 |
| SIMD | `WASM_NO_SIMD` | 10278 | 12480 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 336 | 1255 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3542 | 5293 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 538 | 912 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24970 | 24303 |
| Objects | `WASM_NO_GC` | 20055 | 19406 |
| Other memories | `WASM_NO_MEMORIES` | 1581 | 2137 |
| Memory in pieces | `WASM_NO_PIECES` | 2156 | 1927 |
| WASI | `WASM_NO_WASI` | 4368 | 5290 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6256 | 8104 |
| Saved starts | `WASM_NO_SAVED_START` | 3750 | 2579 |
| Pausing | `WASM_NO_PAUSE` | 6735 | 6364 |
| Stacks | `WASM_NO_STACKS` | 7065 | 7892 |
| Joining | `WASM_NO_JOIN` | 4096 | 7141 |
| Services | `WASM_NO_SERVICES` | 24984 | 25022 |
| Calls of a trap | `WASM_NO_TRACES` | 4753 | 4273 |
| Modules from a server | `WASM_NO_URL` | 3468 | 4465 |
| Kept modules | `WASM_NO_LOADER` | 3727 | 4100 |
| Async in components | `WASM_NO_ASYNC` | 20472 | 20903 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 1717 | 1165 |
| Objects of C# for them | `WASM_LOWERED_VALUES` | 3241 | 2019 |
| Programs for threads | `WASM_ATOMICS` | 3498 | 2377 |
| Signed modules | `WASM_SIGNATURES` | 6120 | 8763 |
| Component Model | `WASM_COMPONENTS` | 96949 | 91366 |
| Proposals that can still change | `WASM_PROPOSALS` | 3935 | 2784 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 5490 | 4748 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7052 | 1860 |

The two lines about modules that `tools/lower` translated are on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63575 | 53789 |
| The same with the validator | | 68596 | 61431 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
