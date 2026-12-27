# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `3f2102ef76ed1408`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 242409 | 225831 |
| **Tiny**, for modules from a server | `TINY` | 180597 | 167984 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 13617 | 10364 |
| SIMD | `WASM_NO_SIMD` | 12757 | 9408 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 921 | 889 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 5544 | 4262 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 683 | 404 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23540 | 23555 |
| Objects | `WASM_NO_GC` | 17912 | 16083 |
| Other memories | `WASM_NO_MEMORIES` | 3502 | 1900 |
| Memory in pieces | `WASM_NO_PIECES` | 7185 | 4549 |
| Translated modules | `WASM_NO_LOWERED` | 5386 | 3825 |
| WASI | `WASM_NO_WASI` | 5254 | 3753 |
| Saved states | `WASM_NO_SNAPSHOTS` | 10159 | 6891 |
| Saved starts | `WASM_NO_SAVED_START` | 4098 | 3081 |
| Pausing | `WASM_NO_PAUSE` | 47860 | 35956 |
| Stacks | `WASM_NO_STACKS` | 10446 | 7005 |
| Joining | `WASM_NO_JOIN` | 7253 | 4093 |
| Services | `WASM_NO_SERVICES` | 54056 | 42169 |
| Files for programs | `WASM_NO_FILES` | 12949 | 8738 |
| Calls of a trap | `WASM_NO_TRACES` | 6998 | 3929 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 1030 | 1189 |
| Unity components | `WASM_NO_BEHAVIOUR` | 43456 | 52757 |
| Modules from a server | `WASM_NO_URL` | 45830 | 33441 |
| Requests of modules | `WASM_NO_HTTP` | 39710 | 28039 |
| Kept modules | `WASM_NO_LOADER` | 7877 | 5052 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 16765 | 18036 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 24918 | 25820 |
| Async in components | `WASM_NO_ASYNC` | 23595 | 19221 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3504 | 2970 |
| The browser's engine | `WASM_BROWSER` | 21 | 4 |
| Signed modules | `WASM_SIGNATURES` | 7129 | 10395 |
| One class for all guests | `WASM_GUESTS` | 50024 | 48193 |
| Fast JavaScript | `WASM_FAST_JAVASCRIPT` | 206911 | 208270 |
| Fast Lua | `WASM_FAST_LUA` | 179543 | 181433 |
| Modules as C# | `WASM_COMPILED` | 8696 | 3330 |
| Component Model | `WASM_COMPONENTS` | 101784 | 95793 |
| Proposals that can still change | `WASM_PROPOSALS` | 4207 | 3516 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 8356 | 8862 |
| Component Model without async, in a game without the validator |  | 71869 | 61696 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 67824 | 59894 |
| The same with the validator | | 71331 | 65385 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 149 KB with gzip, which Unity takes by itself, and 117 with Brotli; Tiny adds 106 and 82, and [the smallest app](../unity/settings.md#the-smallest-app) 76 and 58 ([measured](research/2026-12-27-later-on-the-web.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
