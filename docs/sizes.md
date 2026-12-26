# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `dac250aceefcd3a4`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 192730 | 187684 |
| **Tiny**, for modules from a server | `TINY` | 125703 | 116243 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 11595 | 12829 |
| SIMD | `WASM_NO_SIMD` | 12547 | 11887 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 518 | 1385 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3537 | 6871 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 482 | 963 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 22716 | 24402 |
| Objects | `WASM_NO_GC` | 17743 | 18239 |
| Other memories | `WASM_NO_MEMORIES` | 1349 | 3384 |
| Memory in pieces | `WASM_NO_PIECES` | 1278 | 3418 |
| WASI | `WASM_NO_WASI` | 3392 | 7122 |
| Saved states | `WASM_NO_SNAPSHOTS` | 7339 | 9350 |
| Saved starts | `WASM_NO_SAVED_START` | 1093 | 4181 |
| Pausing | `WASM_NO_PAUSE` | 11682 | 11505 |
| Stacks | `WASM_NO_STACKS` | 3107 | 4878 |
| Joining | `WASM_NO_JOIN` | 3935 | 8206 |
| Services | `WASM_NO_SERVICES` | 24111 | 24845 |
| Calls of a trap | `WASM_NO_TRACES` | 4689 | 5780 |
| Modules from a server | `WASM_NO_URL` | 2783 | 4590 |
| Kept modules | `WASM_NO_LOADER` | 3333 | 4226 |
| Async in components | `WASM_NO_ASYNC` | 23038 | 22015 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 4133 | 3725 |
| Signed modules | `WASM_SIGNATURES` | 7942 | 8997 |
| Component Model | `WASM_COMPONENTS` | 97276 | 91932 |
| Proposals that can still change | `WASM_PROPOSALS` | 4743 | 4223 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 0 | 0 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 9259 | 2872 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 62809 | 52927 |
| The same with the validator | | 69126 | 59614 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
