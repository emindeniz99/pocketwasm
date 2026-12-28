# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `59b0a2d133969ecf`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 205405 | 200831 |
| **Tiny**, for modules from a server | `TINY` | 142864 | 132403 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 8963 | 9870 |
| SIMD | `WASM_NO_SIMD` | 9109 | 10062 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 646 | 407 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3292 | 4049 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 480 | 355 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 22654 | 22594 |
| Objects | `WASM_NO_GC` | 14422 | 15979 |
| Other memories | `WASM_NO_MEMORIES` | 1799 | 1879 |
| Memory in pieces | `WASM_NO_PIECES` | 6830 | 6687 |
| Translated modules | `WASM_NO_LOWERED` | 5115 | 4792 |
| WASI | `WASM_NO_WASI` | 2421 | 3738 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6432 | 6627 |
| Saved starts | `WASM_NO_SAVED_START` | 2020 | 2868 |
| Pausing | `WASM_NO_PAUSE` | 8197 | 8957 |
| Stacks | `WASM_NO_STACKS` | 6869 | 7483 |
| Joining | `WASM_NO_JOIN` | 4873 | 5765 |
| Services | `WASM_NO_SERVICES` | 11997 | 12748 |
| Files for programs | `WASM_NO_FILES` | 7428 | 8394 |
| Calls of a trap | `WASM_NO_TRACES` | 3274 | 3464 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 408 | 677 |
| Unity components | `WASM_NO_BEHAVIOUR` | 18443 | 24724 |
| Modules from a server | `WASM_NO_URL` | 4630 | 5316 |
| Kept modules | `WASM_NO_LOADER` | 4674 | 4503 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 19878 | 18932 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 25711 | 26273 |
| Async in components | `WASM_NO_ASYNC` | 24253 | 18416 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 2161 | 1965 |
| The browser's engine | `WASM_BROWSER` | 426 | 152 |
| Signed modules | `WASM_SIGNATURES` | 9899 | 10562 |
| One class for all guests | `WASM_GUESTS` | 52019 | 47899 |
| Fast JavaScript | `WASM_FAST_JAVASCRIPT` | 201737 | 206121 |
| Fast Lua | `WASM_FAST_LUA` | 172710 | 179785 |
| Modules as C# | `WASM_COMPILED` | 12648 | 4183 |
| Component Model | `WASM_COMPONENTS` | 103271 | 94613 |
| Proposals that can still change | `WASM_PROPOSALS` | 5132 | 3736 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 11157 | 9138 |
| Component Model without async, in a game without the validator |  | 65617 | 60913 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 68339 | 60494 |
| The same with the validator | | 73953 | 66825 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 149 KB with gzip, which Unity takes by itself, and 117 with Brotli; Tiny adds 106 and 82, and [the smallest app](../unity/settings.md#the-smallest-app) 76 and 58 ([measured](research/2026-12-27-later-on-the-web.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
