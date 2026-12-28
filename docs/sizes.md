# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `ee3d49b4783084b2`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 204982 | 200713 |
| **Tiny**, for modules from a server | `TINY` | 143406 | 132180 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 8105 | 9384 |
| SIMD | `WASM_NO_SIMD` | 8463 | 9247 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 360 | 32 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3516 | 3867 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 139 | 3 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 22136 | 22273 |
| Objects | `WASM_NO_GC` | 13873 | 15059 |
| Other memories | `WASM_NO_MEMORIES` | 1309 | 1993 |
| Memory in pieces | `WASM_NO_PIECES` | 6324 | 6891 |
| Translated modules | `WASM_NO_LOWERED` | 4609 | 4612 |
| WASI | `WASM_NO_WASI` | 1790 | 3532 |
| Saved states | `WASM_NO_SNAPSHOTS` | 5722 | 6385 |
| Saved starts | `WASM_NO_SAVED_START` | 1368 | 2806 |
| Pausing | `WASM_NO_PAUSE` | 7622 | 8653 |
| Stacks | `WASM_NO_STACKS` | 6357 | 7740 |
| Joining | `WASM_NO_JOIN` | 4363 | 5553 |
| Services | `WASM_NO_SERVICES` | 11643 | 12370 |
| Files for programs | `WASM_NO_FILES` | 7015 | 8456 |
| Calls of a trap | `WASM_NO_TRACES` | 2519 | 3197 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 183 | 284 |
| Unity components | `WASM_NO_BEHAVIOUR` | 17207 | 23500 |
| Modules from a server | `WASM_NO_URL` | 4602 | 4993 |
| Kept modules | `WASM_NO_LOADER` | 4511 | 4384 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 19492 | 19094 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 25769 | 26670 |
| Async in components | `WASM_NO_ASYNC` | 24373 | 19057 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 2858 | 2125 |
| The browser's engine | `WASM_BROWSER` | 1399 | 860 |
| Signed modules | `WASM_SIGNATURES` | 10250 | 11089 |
| One class for all guests | `WASM_GUESTS` | 52527 | 48357 |
| Fast JavaScript | `WASM_FAST_JAVASCRIPT` | 201158 | 205756 |
| Fast Lua | `WASM_FAST_LUA` | 172375 | 179446 |
| Modules as C# | `WASM_COMPILED` | 12975 | 4204 |
| Component Model | `WASM_COMPONENTS` | 103965 | 95253 |
| Proposals that can still change | `WASM_PROPOSALS` | 5473 | 4663 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 11641 | 8796 |
| Component Model without async, in a game without the validator |  | 65301 | 60373 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 68339 | 60494 |
| The same with the validator | | 73953 | 66825 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 149 KB with gzip, which Unity takes by itself, and 117 with Brotli; Tiny adds 106 and 82, and [the smallest app](../unity/settings.md#the-smallest-app) 76 and 58 ([measured](research/2026-12-27-later-on-the-web.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
