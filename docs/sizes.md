# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `677e6c696153ac27`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 199883 | 193942 |
| **Tiny**, for modules from a server | `TINY` | 130183 | 121243 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 11635 | 11802 |
| SIMD | `WASM_NO_SIMD` | 10726 | 12297 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 689 | 1373 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3691 | 5389 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 640 | 831 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 25186 | 24142 |
| Objects | `WASM_NO_GC` | 20271 | 19245 |
| Other memories | `WASM_NO_MEMORIES` | 1627 | 2450 |
| Memory in pieces | `WASM_NO_PIECES` | 2369 | 1725 |
| WASI | `WASM_NO_WASI` | 4633 | 5125 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6371 | 8210 |
| Saved starts | `WASM_NO_SAVED_START` | 3613 | 2386 |
| Pausing | `WASM_NO_PAUSE` | 6408 | 6783 |
| Stacks | `WASM_NO_STACKS` | 7584 | 7879 |
| Joining | `WASM_NO_JOIN` | 4362 | 7439 |
| Services | `WASM_NO_SERVICES` | 25238 | 25031 |
| Calls of a trap | `WASM_NO_TRACES` | 4863 | 3943 |
| Modules from a server | `WASM_NO_URL` | 3926 | 4632 |
| Kept modules | `WASM_NO_LOADER` | 3576 | 3895 |
| Async in components | `WASM_NO_ASYNC` | 20720 | 21179 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 7384 | 5288 |
| Programs for threads | `WASM_ATOMICS` | 3299 | 2508 |
| Signed modules | `WASM_SIGNATURES` | 5674 | 8868 |
| Component Model | `WASM_COMPONENTS` | 96923 | 91441 |
| Proposals that can still change | `WASM_PROPOSALS` | 3722 | 2778 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 5087 | 4747 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 6774 | 2515 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63575 | 53789 |
| The same with the validator | | 68596 | 61431 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
