# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `801e10a4a343efdd`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 203544 | 196397 |
| **Tiny**, for modules from a server | `TINY` | 134858 | 123989 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9301 | 11777 |
| SIMD | `WASM_NO_SIMD` | 9819 | 10937 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1297 | 626 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4509 | 4710 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 1125 | 197 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 25327 | 24151 |
| Objects | `WASM_NO_GC` | 19279 | 18296 |
| Other memories | `WASM_NO_MEMORIES` | 2303 | 1789 |
| Memory in pieces | `WASM_NO_PIECES` | 2189 | 1268 |
| WASI | `WASM_NO_WASI` | 5158 | 4438 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6077 | 7222 |
| Saved starts | `WASM_NO_SAVED_START` | 2686 | 2402 |
| Pausing | `WASM_NO_PAUSE` | 7010 | 6182 |
| Stacks | `WASM_NO_STACKS` | 6906 | 7858 |
| Joining | `WASM_NO_JOIN` | 5466 | 6053 |
| Services | `WASM_NO_SERVICES` | 25622 | 24122 |
| Calls of a trap | `WASM_NO_TRACES` | 4830 | 3349 |
| Unity components | `WASM_NO_BEHAVIOUR` | 17046 | 21972 |
| Modules from a server | `WASM_NO_URL` | 3936 | 3819 |
| Kept modules | `WASM_NO_LOADER` | 4542 | 3732 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 14208 | 8021 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 27405 | 23599 |
| Async in components | `WASM_NO_ASYNC` | 22632 | 18778 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 6521 | 5641 |
| Programs for threads | `WASM_ATOMICS` | 2434 | 2906 |
| The browser's engine | `WASM_BROWSER` | 108 | 234 |
| Signed modules | `WASM_SIGNATURES` | 6428 | 8857 |
| One class for all guests | `WASM_GUESTS` | 45367 | 36170 |
| Component Model | `WASM_COMPONENTS` | 100079 | 93204 |
| Proposals that can still change | `WASM_PROPOSALS` | 3135 | 3141 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4533 | 5221 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 8857 | 2482 |
| Component Model without async, in a game without the validator |  | 65417 | 61512 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 65259 | 57107 |
| The same with the validator | | 70902 | 63033 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 148 KB with gzip, which Unity takes by itself, and 113 with Brotli; Tiny adds 101 and 73 ([measured](research/2026-12-27-the-size-in-webgl.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
