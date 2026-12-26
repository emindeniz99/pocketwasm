# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `99147ab6be857869`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 199693 | 194108 |
| **Tiny**, for modules from a server | `TINY` | 130183 | 121243 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 11042 | 11702 |
| SIMD | `WASM_NO_SIMD` | 10291 | 12496 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 366 | 1262 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3586 | 5301 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 583 | 929 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24996 | 24308 |
| Objects | `WASM_NO_GC` | 20081 | 19411 |
| Other memories | `WASM_NO_MEMORIES` | 1600 | 2136 |
| Memory in pieces | `WASM_NO_PIECES` | 2137 | 1918 |
| WASI | `WASM_NO_WASI` | 4396 | 5290 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6257 | 8106 |
| Saved starts | `WASM_NO_SAVED_START` | 3783 | 2589 |
| Pausing | `WASM_NO_PAUSE` | 6759 | 6369 |
| Stacks | `WASM_NO_STACKS` | 7076 | 7905 |
| Joining | `WASM_NO_JOIN` | 4124 | 7138 |
| Services | `WASM_NO_SERVICES` | 24994 | 25025 |
| Calls of a trap | `WASM_NO_TRACES` | 4770 | 4276 |
| Modules from a server | `WASM_NO_URL` | 3528 | 4460 |
| Kept modules | `WASM_NO_LOADER` | 3744 | 4107 |
| Async in components | `WASM_NO_ASYNC` | 20466 | 20899 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 1717 | 1165 |
| Objects of C# for them | `WASM_LOWERED_VALUES` | 2316 | 2192 |
| Programs for threads | `WASM_ATOMICS` | 3439 | 2375 |
| Signed modules | `WASM_SIGNATURES` | 6090 | 8747 |
| Component Model | `WASM_COMPONENTS` | 96937 | 91360 |
| Proposals that can still change | `WASM_PROPOSALS` | 3872 | 2778 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 5448 | 4743 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7021 | 1856 |

The two lines about modules that `tools/lower` translated are on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63575 | 53789 |
| The same with the validator | | 68596 | 61431 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
