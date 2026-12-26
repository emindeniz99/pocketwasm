# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `2e539134964dfee6`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 184171 | 179053 |
| **Tiny**, for modules from a server | `TINY` | 116614 | 107701 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9634 | 11069 |
| SIMD | `WASM_NO_SIMD` | 9085 | 9929 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 958 | 1358 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4962 | 5673 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 396 | 1346 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24205 | 25335 |
| Objects | `WASM_NO_GC` | 15972 | 17497 |
| Other memories | `WASM_NO_MEMORIES` | 3284 | 2921 |
| Memory in pieces | `WASM_NO_PIECES` | 2505 | 2092 |
| WASI | `WASM_NO_WASI` | 5299 | 6842 |
| Saved states | `WASM_NO_SNAPSHOTS` | 7019 | 7731 |
| Saved starts | `WASM_NO_SAVED_START` | 2985 | 2921 |
| Pausing | `WASM_NO_PAUSE` | 7887 | 7651 |
| Stacks | `WASM_NO_STACKS` | 8098 | 8014 |
| Joining | `WASM_NO_JOIN` | 5724 | 6656 |
| Services | `WASM_NO_SERVICES` | 7910 | 9146 |
| Calls of a trap | `WASM_NO_TRACES` | 6136 | 5266 |
| Unity components | `WASM_NO_BEHAVIOUR` | 14541 | 20216 |
| Modules from a server | `WASM_NO_URL` | 4074 | 5254 |
| Kept modules | `WASM_NO_LOADER` | 4712 | 4876 |
| Async in components | `WASM_NO_ASYNC` | 23181 | 19510 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 5390 | 3203 |
| Signed modules | `WASM_SIGNATURES` | 10065 | 11299 |
| Component Model | `WASM_COMPONENTS` | 99127 | 93771 |
| Proposals that can still change | `WASM_PROPOSALS` | 5688 | 5306 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 8537 | 7267 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 11016 | 2453 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 2390 | 3113 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63725 | 54859 |
| The same with the validator | | 68619 | 61518 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
