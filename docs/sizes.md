# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `caa8a13eca748cb7`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 201526 | 194598 |
| **Tiny**, for modules from a server | `TINY` | 130411 | 121999 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 10982 | 11167 |
| SIMD | `WASM_NO_SIMD` | 9967 | 10684 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1486 | 37 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3963 | 4991 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 908 | 195 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24854 | 23829 |
| Objects | `WASM_NO_GC` | 20374 | 18986 |
| Other memories | `WASM_NO_MEMORIES` | 2470 | 1507 |
| Memory in pieces | `WASM_NO_PIECES` | 2231 | 1169 |
| WASI | `WASM_NO_WASI` | 4697 | 3993 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6406 | 6939 |
| Saved starts | `WASM_NO_SAVED_START` | 2652 | 1703 |
| Pausing | `WASM_NO_PAUSE` | 6889 | 6224 |
| Stacks | `WASM_NO_STACKS` | 6986 | 6955 |
| Joining | `WASM_NO_JOIN` | 4747 | 5800 |
| Services | `WASM_NO_SERVICES` | 24760 | 24164 |
| Calls of a trap | `WASM_NO_TRACES` | 4814 | 3206 |
| Unity components | `WASM_NO_BEHAVIOUR` | 17198 | 20594 |
| Modules from a server | `WASM_NO_URL` | 3460 | 3194 |
| Kept modules | `WASM_NO_LOADER` | 4330 | 2443 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 8200 | 7890 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 25793 | 24228 |
| Async in components | `WASM_NO_ASYNC` | 22030 | 19995 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3305 | 3249 |
| Signed modules | `WASM_SIGNATURES` | 5229 | 9550 |
| One class for all guests | `WASM_GUESTS` | 39017 | 35564 |
| Component Model | `WASM_COMPONENTS` | 98992 | 92884 |
| Proposals that can still change | `WASM_PROPOSALS` | 3122 | 3499 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4444 | 4875 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7596 | 2790 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 4406 | 2463 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63831 | 54859 |
| The same with the validator | | 68771 | 61518 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
