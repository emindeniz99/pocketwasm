# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `2e78483aa7665a6f`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 197932 | 193579 |
| **Tiny**, for modules from a server | `TINY` | 117719 | 111064 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 12008 | 12335 |
| SIMD | `WASM_NO_SIMD` | 11623 | 11553 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1275 | 975 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3929 | 4542 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 737 | 127 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23945 | 22322 |
| Objects | `WASM_NO_GC` | 19786 | 17467 |
| Other memories | `WASM_NO_MEMORIES` | 2461 | 1949 |
| Memory in pieces | `WASM_NO_PIECES` | 1612 | 997 |
| WASI | `WASM_NO_WASI` | 4287 | 5826 |
| Saved states | `WASM_NO_SNAPSHOTS` | 7546 | 8894 |
| Saved starts | `WASM_NO_SAVED_START` | 2603 | 1760 |
| Pausing | `WASM_NO_PAUSE` | 10242 | 10211 |
| Stacks | `WASM_NO_STACKS` | 7520 | 8206 |
| Joining | `WASM_NO_JOIN` | 5321 | 6689 |
| Services | `WASM_NO_SERVICES` | 16539 | 15102 |
| Files for programs | `WASM_NO_FILES` | 10015 | 10984 |
| Calls of a trap | `WASM_NO_TRACES` | 4620 | 4111 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 1433 | 545 |
| Unity components | `WASM_NO_BEHAVIOUR` | 21255 | 24924 |
| Modules from a server | `WASM_NO_URL` | 5832 | 7014 |
| Kept modules | `WASM_NO_LOADER` | 5325 | 5767 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 20874 | 17227 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 28936 | 27271 |
| Async in components | `WASM_NO_ASYNC` | 21756 | 20554 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 4887 | 4935 |
| Programs for threads | `WASM_ATOMICS` | 3141 | 2584 |
| The browser's engine | `WASM_BROWSER` | 398 | 835 |
| Signed modules | `WASM_SIGNATURES` | 6056 | 9285 |
| One class for all guests | `WASM_GUESTS` | 54040 | 47498 |
| Component Model | `WASM_COMPONENTS` | 99866 | 92905 |
| Proposals that can still change | `WASM_PROPOSALS` | 3160 | 3509 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 6707 | 7508 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7226 | 2536 |
| Component Model without async, in a game without the validator |  | 68486 | 60953 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 67471 | 60260 |
| The same with the validator | | 71239 | 65902 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 148 KB with gzip, which Unity takes by itself, and 113 with Brotli; Tiny adds 101 and 73 ([measured](research/2026-12-27-the-size-in-webgl.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
