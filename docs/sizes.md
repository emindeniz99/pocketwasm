# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `aaf841ffdb69a96d`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 199055 | 193958 |
| **Tiny**, for modules from a server | `TINY` | 130218 | 122204 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9315 | 11413 |
| SIMD | `WASM_NO_SIMD` | 9936 | 11655 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 576 | 645 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 2713 | 5230 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 1019 | 365 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23333 | 24100 |
| Objects | `WASM_NO_GC` | 18010 | 19185 |
| Other memories | `WASM_NO_MEMORIES` | 1121 | 1823 |
| Memory in pieces | `WASM_NO_PIECES` | 1142 | 2038 |
| WASI | `WASM_NO_WASI` | 3181 | 5016 |
| Saved states | `WASM_NO_SNAPSHOTS` | 5424 | 7176 |
| Saved starts | `WASM_NO_SAVED_START` | 1226 | 2070 |
| Pausing | `WASM_NO_PAUSE` | 5142 | 5443 |
| Stacks | `WASM_NO_STACKS` | 5853 | 7568 |
| Joining | `WASM_NO_JOIN` | 3618 | 6221 |
| Services | `WASM_NO_SERVICES` | 23661 | 24754 |
| Calls of a trap | `WASM_NO_TRACES` | 3001 | 3521 |
| Unity components | `WASM_NO_BEHAVIOUR` | 18375 | 22177 |
| Modules from a server | `WASM_NO_URL` | 2773 | 3715 |
| Kept modules | `WASM_NO_LOADER` | 2496 | 4175 |
| Async in components | `WASM_NO_ASYNC` | 20734 | 20074 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 4297 | 2878 |
| Signed modules | `WASM_SIGNATURES` | 6526 | 9159 |
| Component Model | `WASM_COMPONENTS` | 98525 | 91417 |
| Proposals that can still change | `WASM_PROPOSALS` | 4596 | 3455 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 5704 | 5071 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7876 | 2451 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 1357 | 778 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63369 | 54439 |
| The same with the validator | | 68182 | 61636 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
