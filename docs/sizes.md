# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `8a3b0009e2c96cea`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 197986 | 193459 |
| **Tiny**, for modules from a server | `TINY` | 117964 | 110735 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 11794 | 12343 |
| SIMD | `WASM_NO_SIMD` | 11110 | 11828 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 467 | 738 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3647 | 5400 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 29 | 126 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23779 | 22381 |
| Objects | `WASM_NO_GC` | 19228 | 17534 |
| Other memories | `WASM_NO_MEMORIES` | 2498 | 1838 |
| Memory in pieces | `WASM_NO_PIECES` | 1058 | 636 |
| WASI | `WASM_NO_WASI` | 3585 | 5878 |
| Saved states | `WASM_NO_SNAPSHOTS` | 7050 | 8918 |
| Saved starts | `WASM_NO_SAVED_START` | 2320 | 2234 |
| Pausing | `WASM_NO_PAUSE` | 10678 | 9806 |
| Stacks | `WASM_NO_STACKS` | 6997 | 7824 |
| Joining | `WASM_NO_JOIN` | 4676 | 6747 |
| Services | `WASM_NO_SERVICES` | 15980 | 15050 |
| Files for programs | `WASM_NO_FILES` | 9506 | 10885 |
| Calls of a trap | `WASM_NO_TRACES` | 4105 | 4019 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 842 | 537 |
| Unity components | `WASM_NO_BEHAVIOUR` | 20663 | 25027 |
| Modules from a server | `WASM_NO_URL` | 5619 | 7139 |
| Kept modules | `WASM_NO_LOADER` | 5252 | 5511 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 21186 | 17493 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 28563 | 27191 |
| Async in components | `WASM_NO_ASYNC` | 21673 | 20133 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 4897 | 5092 |
| Programs for threads | `WASM_ATOMICS` | 3734 | 2520 |
| The browser's engine | `WASM_BROWSER` | 498 | 977 |
| Signed modules | `WASM_SIGNATURES` | 6435 | 9003 |
| One class for all guests | `WASM_GUESTS` | 54190 | 47623 |
| Component Model | `WASM_COMPONENTS` | 100278 | 93130 |
| Proposals that can still change | `WASM_PROPOSALS` | 3721 | 3538 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 7166 | 7939 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7883 | 2711 |
| Component Model without async, in a game without the validator |  | 68574 | 61558 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 67786 | 60137 |
| The same with the validator | | 71388 | 65452 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 148 KB with gzip, which Unity takes by itself, and 113 with Brotli; Tiny adds 101 and 73 ([measured](research/2026-12-27-the-size-in-webgl.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
