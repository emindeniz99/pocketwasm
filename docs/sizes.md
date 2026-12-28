# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `333fdc7268eef165`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | `FULL` | 230609 | 224015 |
| **Tiny**, which a new project has | `TINY` | 172257 | 167502 |
| Tiny, in a game that asks no server | `OFFLINE` | 143600 | 133500 |
| The smallest: that, without all that Tiny has for later | `LEAN` | 105000 | 100000 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9279 | 8989 |
| SIMD | `WASM_NO_SIMD` | 9792 | 9720 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1007 | 515 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4214 | 3574 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 554 | 130 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24916 | 22257 |
| Objects | `WASM_NO_GC` | 17256 | 16358 |
| Other memories | `WASM_NO_MEMORIES` | 2210 | 954 |
| Memory in pieces | `WASM_NO_PIECES` | 7521 | 6044 |
| Translated modules | `WASM_NO_LOWERED` | 6070 | 5392 |
| WASI | `WASM_NO_WASI` | 3965 | 3034 |
| Saved states | `WASM_NO_SNAPSHOTS` | 7377 | 6553 |
| Saved starts | `WASM_NO_SAVED_START` | 2796 | 1793 |
| Pausing | `WASM_NO_PAUSE` | 32969 | 30657 |
| Stacks | `WASM_NO_STACKS` | 7770 | 7111 |
| Joining | `WASM_NO_JOIN` | 5205 | 3762 |
| Services | `WASM_NO_SERVICES` | 36971 | 35582 |
| Files for programs | `WASM_NO_FILES` | 9239 | 7803 |
| Calls of a trap | `WASM_NO_TRACES` | 4312 | 2834 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 1144 | 369 |
| Unity components | `WASM_NO_BEHAVIOUR` | 31361 | 46995 |
| Modules from a server | `WASM_NO_URL` | 29081 | 27952 |
| Requests of modules | `WASM_NO_HTTP` | 24575 | 22835 |
| Kept modules | `WASM_NO_LOADER` | 5304 | 4569 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 21963 | 18375 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 25989 | 26706 |
| Async in components | `WASM_NO_ASYNC` | 23530 | 19115 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 1297 | 2780 |
| The browser's engine | `WASM_BROWSER` | 256 | 850 |
| Signed modules | `WASM_SIGNATURES` | 7163 | 11124 |
| One class for all guests | `WASM_GUESTS` | 51490 | 49487 |
| Fast JavaScript | `WASM_FAST_JAVASCRIPT` | 204773 | 206604 |
| Fast Lua | `WASM_FAST_LUA` | 178263 | 181116 |
| Modules as C# | `WASM_COMPILED` | 10058 | 3766 |
| Component Model | `WASM_COMPONENTS` | 103125 | 95257 |
| Proposals that can still change | `WASM_PROPOSALS` | 2390 | 4323 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 9799 | 8258 |
| Component Model without async, in a game without the validator |  | 67471 | 61658 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 69003 | 61404 |
| The same with the validator | | 73979 | 66956 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 172 KB with gzip, which Unity takes by itself, and 129 with Brotli; Tiny adds 129 and 95, without a network 109 and 80, and [the smallest app](../unity/settings.md#the-smallest-app) 77 and 59 ([measured](research/2026-12-27-later-on-the-web.md#with-requests) on 2026-12-28 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
