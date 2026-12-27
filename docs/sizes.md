# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `a432188e5a49b971`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 189412 | 181448 |
| **Tiny**, for modules from a server | `TINY` | 118948 | 110056 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 12291 | 10967 |
| SIMD | `WASM_NO_SIMD` | 12567 | 10011 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 651 | 1064 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 6389 | 5993 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 821 | 440 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 25642 | 24389 |
| Objects | `WASM_NO_GC` | 19187 | 17778 |
| Other memories | `WASM_NO_MEMORIES` | 3544 | 2534 |
| Memory in pieces | `WASM_NO_PIECES` | 3104 | 1598 |
| WASI | `WASM_NO_WASI` | 7606 | 7109 |
| Saved states | `WASM_NO_SNAPSHOTS` | 10111 | 7692 |
| Saved starts | `WASM_NO_SAVED_START` | 4290 | 3184 |
| Pausing | `WASM_NO_PAUSE` | 9845 | 7300 |
| Stacks | `WASM_NO_STACKS` | 9640 | 7323 |
| Joining | `WASM_NO_JOIN` | 8191 | 7100 |
| Services | `WASM_NO_SERVICES` | 12253 | 10913 |
| Calls of a trap | `WASM_NO_TRACES` | 6751 | 4688 |
| Unity components | `WASM_NO_BEHAVIOUR` | 18036 | 20646 |
| Modules from a server | `WASM_NO_URL` | 6421 | 4918 |
| Kept modules | `WASM_NO_LOADER` | 5881 | 4492 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 10431 | 9616 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 27238 | 24899 |
| Async in components | `WASM_NO_ASYNC` | 23798 | 20547 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 5828 | 5446 |
| Programs for threads | `WASM_ATOMICS` | 4302 | 4490 |
| The browser's engine | `WASM_BROWSER` | 88 | 605 |
| Signed modules | `WASM_SIGNATURES` | 6735 | 11862 |
| One class for all guests | `WASM_GUESTS` | 44205 | 40127 |
| Component Model | `WASM_COMPONENTS` | 97916 | 94707 |
| Proposals that can still change | `WASM_PROPOSALS` | 5506 | 6154 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 6031 | 7678 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7455 | 4201 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63882 | 54796 |
| The same with the validator | | 68679 | 61499 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
