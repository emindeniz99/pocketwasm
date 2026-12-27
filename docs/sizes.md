# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `4ca382dbf03954d2`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 197618 | 192876 |
| **Tiny**, for modules from a server | `TINY` | 126263 | 117967 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 10607 | 13312 |
| SIMD | `WASM_NO_SIMD` | 11268 | 12919 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 475 | 889 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 2701 | 7206 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 300 | 454 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23603 | 23478 |
| Objects | `WASM_NO_GC` | 18104 | 18089 |
| Other memories | `WASM_NO_MEMORIES` | 1139 | 2780 |
| Memory in pieces | `WASM_NO_PIECES` | 173 | 1932 |
| WASI | `WASM_NO_WASI` | 4561 | 6410 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6432 | 8559 |
| Saved starts | `WASM_NO_SAVED_START` | 1672 | 3678 |
| Pausing | `WASM_NO_PAUSE` | 8874 | 11370 |
| Stacks | `WASM_NO_STACKS` | 6396 | 9300 |
| Joining | `WASM_NO_JOIN` | 4528 | 7598 |
| Services | `WASM_NO_SERVICES` | 13594 | 13240 |
| Calls of a trap | `WASM_NO_TRACES` | 3406 | 4938 |
| Unity components | `WASM_NO_BEHAVIOUR` | 23143 | 26767 |
| Modules from a server | `WASM_NO_URL` | 5690 | 8148 |
| Kept modules | `WASM_NO_LOADER` | 4832 | 5853 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 15036 | 9920 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 29271 | 26633 |
| Async in components | `WASM_NO_ASYNC` | 21589 | 20788 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 3998 | 4389 |
| Programs for threads | `WASM_ATOMICS` | 3973 | 3241 |
| The browser's engine | `WASM_BROWSER` | 732 | 414 |
| Signed modules | `WASM_SIGNATURES` | 6992 | 8289 |
| One class for all guests | `WASM_GUESTS` | 49934 | 39459 |
| Component Model | `WASM_COMPONENTS` | 99134 | 92800 |
| Proposals that can still change | `WASM_PROPOSALS` | 4993 | 3440 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 6302 | 5312 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 8672 | 2734 |
| Component Model without async, in a game without the validator |  | 67203 | 61618 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 68464 | 59451 |
| The same with the validator | | 72005 | 66423 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 148 KB with gzip, which Unity takes by itself, and 113 with Brotli; Tiny adds 101 and 73 ([measured](research/2026-12-27-the-size-in-webgl.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
