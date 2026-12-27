# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `2258b0b7f89453d7`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 201776 | 195424 |
| **Tiny**, for modules from a server | `TINY` | 132842 | 124007 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9196 | 10780 |
| SIMD | `WASM_NO_SIMD` | 10784 | 10551 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 124 | 1282 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3685 | 4695 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 287 | 619 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24228 | 24121 |
| Objects | `WASM_NO_GC` | 18153 | 18489 |
| Other memories | `WASM_NO_MEMORIES` | 2039 | 2517 |
| Memory in pieces | `WASM_NO_PIECES` | 1262 | 1174 |
| WASI | `WASM_NO_WASI` | 3647 | 4612 |
| Saved states | `WASM_NO_SNAPSHOTS` | 5604 | 6534 |
| Saved starts | `WASM_NO_SAVED_START` | 2007 | 2497 |
| Pausing | `WASM_NO_PAUSE` | 5705 | 5618 |
| Stacks | `WASM_NO_STACKS` | 5719 | 7117 |
| Joining | `WASM_NO_JOIN` | 4623 | 6678 |
| Services | `WASM_NO_SERVICES` | 24468 | 24273 |
| Calls of a trap | `WASM_NO_TRACES` | 3347 | 3612 |
| Unity components | `WASM_NO_BEHAVIOUR` | 16798 | 21571 |
| Modules from a server | `WASM_NO_URL` | 3459 | 3876 |
| Kept modules | `WASM_NO_LOADER` | 2996 | 3699 |
| Async in components | `WASM_NO_ASYNC` | 21189 | 19203 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3865 | 3108 |
| Signed modules | `WASM_SIGNATURES` | 5443 | 9600 |
| Component Model | `WASM_COMPONENTS` | 98228 | 92369 |
| Proposals that can still change | `WASM_PROPOSALS` | 3467 | 3677 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 5022 | 4919 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 8577 | 2271 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 4250 | 1320 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 65345 | 57132 |
| The same with the validator | | 70738 | 62812 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
