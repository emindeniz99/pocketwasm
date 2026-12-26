# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `189fed73904aaa98`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 200168 | 194610 |
| **Tiny**, for modules from a server | `TINY` | 130506 | 122706 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 8530 | 12777 |
| SIMD | `WASM_NO_SIMD` | 9722 | 11631 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 582 | 518 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3837 | 4929 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 206 | 592 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23788 | 24335 |
| Objects | `WASM_NO_GC` | 18757 | 19395 |
| Other memories | `WASM_NO_MEMORIES` | 1375 | 1847 |
| Memory in pieces | `WASM_NO_PIECES` | 1445 | 2137 |
| WASI | `WASM_NO_WASI` | 3842 | 5278 |
| Saved states | `WASM_NO_SNAPSHOTS` | 5054 | 7281 |
| Saved starts | `WASM_NO_SAVED_START` | 1845 | 3002 |
| Pausing | `WASM_NO_PAUSE` | 6040 | 6416 |
| Stacks | `WASM_NO_STACKS` | 6001 | 8327 |
| Joining | `WASM_NO_JOIN` | 4948 | 5850 |
| Services | `WASM_NO_SERVICES` | 23845 | 24703 |
| Calls of a trap | `WASM_NO_TRACES` | 3629 | 3732 |
| Unity components | `WASM_NO_BEHAVIOUR` | 17739 | 21391 |
| Modules from a server | `WASM_NO_URL` | 3507 | 3477 |
| Kept modules | `WASM_NO_LOADER` | 3465 | 3642 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 11741 | 8030 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 26122 | 23512 |
| Async in components | `WASM_NO_ASYNC` | 18869 | 20060 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3443 | 2264 |
| Signed modules | `WASM_SIGNATURES` | 5985 | 8887 |
| One class for all guests | `WASM_GUESTS` | 43153 | 35323 |
| Component Model | `WASM_COMPONENTS` | 96929 | 91504 |
| Proposals that can still change | `WASM_PROPOSALS` | 4127 | 3220 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4552 | 4177 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7584 | 1852 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 3156 | 1163 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63725 | 54859 |
| The same with the validator | | 68619 | 61518 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
