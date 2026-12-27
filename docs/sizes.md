# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `f738bf06739d6e73`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 203291 | 196476 |
| **Tiny**, for modules from a server | `TINY` | 131198 | 122776 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9231 | 11202 |
| SIMD | `WASM_NO_SIMD` | 9613 | 10577 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 976 | 223 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3701 | 4603 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 248 | 415 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24805 | 23588 |
| Objects | `WASM_NO_GC` | 18830 | 17886 |
| Other memories | `WASM_NO_MEMORIES` | 2101 | 2003 |
| Memory in pieces | `WASM_NO_PIECES` | 1419 | 477 |
| WASI | `WASM_NO_WASI` | 5244 | 4562 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6259 | 6990 |
| Saved starts | `WASM_NO_SAVED_START` | 2668 | 2115 |
| Pausing | `WASM_NO_PAUSE` | 8187 | 9055 |
| Stacks | `WASM_NO_STACKS` | 6879 | 6975 |
| Joining | `WASM_NO_JOIN` | 5521 | 5891 |
| Services | `WASM_NO_SERVICES` | 15305 | 14197 |
| Files for programs | `WASM_NO_FILES` | 8182 | 8750 |
| Calls of a trap | `WASM_NO_TRACES` | 4878 | 4763 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 786 | 258 |
| Unity components | `WASM_NO_BEHAVIOUR` | 24711 | 26800 |
| Modules from a server | `WASM_NO_URL` | 6286 | 5988 |
| Kept modules | `WASM_NO_LOADER` | 5740 | 5361 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 14983 | 11518 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 29644 | 28108 |
| Async in components | `WASM_NO_ASYNC` | 23261 | 19358 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 5862 | 4093 |
| Programs for threads | `WASM_ATOMICS` | 2587 | 2584 |
| The browser's engine | `WASM_BROWSER` | 168 | 332 |
| Signed modules | `WASM_SIGNATURES` | 6915 | 8589 |
| One class for all guests | `WASM_GUESTS` | 50008 | 42307 |
| Component Model | `WASM_COMPONENTS` | 101697 | 94308 |
| Proposals that can still change | `WASM_PROPOSALS` | 3434 | 2941 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 8967 | 7041 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 8396 | 2381 |
| Component Model without async, in a game without the validator |  | 65976 | 61119 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 70011 | 61100 |
| The same with the validator | | 73848 | 66825 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 148 KB with gzip, which Unity takes by itself, and 113 with Brotli; Tiny adds 101 and 73 ([measured](research/2026-12-27-the-size-in-webgl.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
