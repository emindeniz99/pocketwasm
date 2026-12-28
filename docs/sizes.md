# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `0b55e6b28a72d3a2`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | `FULL` | 230567 | 224099 |
| **Tiny**, which a new project has | `TINY` | 172181 | 167459 |
| Tiny, in a game that asks no server | `OFFLINE` | 143641 | 133303 |
| The smallest: that, without all that Tiny has for later | `LEAN` | 104541 | 98094 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 9188 | 9119 |
| SIMD | `WASM_NO_SIMD` | 9779 | 9833 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 943 | 479 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4182 | 3695 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 757 | 411 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24968 | 22383 |
| Objects | `WASM_NO_GC` | 17310 | 16267 |
| Other memories | `WASM_NO_MEMORIES` | 2229 | 1191 |
| Memory in pieces | `WASM_NO_PIECES` | 7532 | 6235 |
| Translated modules | `WASM_NO_LOWERED` | 5786 | 5389 |
| WASI | `WASM_NO_WASI` | 3854 | 3241 |
| Saved states | `WASM_NO_SNAPSHOTS` | 7413 | 6716 |
| Saved starts | `WASM_NO_SAVED_START` | 2792 | 1979 |
| Pausing | `WASM_NO_PAUSE` | 33013 | 30781 |
| Stacks | `WASM_NO_STACKS` | 7662 | 7054 |
| Joining | `WASM_NO_JOIN` | 5242 | 3825 |
| Services | `WASM_NO_SERVICES` | 36902 | 35661 |
| Files for programs | `WASM_NO_FILES` | 8733 | 7849 |
| Calls of a trap | `WASM_NO_TRACES` | 4285 | 3120 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 1104 | 444 |
| Unity components | `WASM_NO_BEHAVIOUR` | 31319 | 47079 |
| Modules from a server | `WASM_NO_URL` | 29110 | 28193 |
| Requests of modules | `WASM_NO_HTTP` | 24182 | 22905 |
| Kept modules | `WASM_NO_LOADER` | 5244 | 4762 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 21832 | 18460 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 25866 | 26722 |
| Async in components | `WASM_NO_ASYNC` | 23791 | 19125 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 1613 | 2421 |
| The browser's engine | `WASM_BROWSER` | 316 | 788 |
| Signed modules | `WASM_SIGNATURES` | 7100 | 11031 |
| One class for all guests | `WASM_GUESTS` | 51448 | 49324 |
| Fast JavaScript | `WASM_FAST_JAVASCRIPT` | 204691 | 206662 |
| Fast Lua | `WASM_FAST_LUA` | 178150 | 181149 |
| Modules as C# | `WASM_COMPILED` | 10211 | 3718 |
| Component Model | `WASM_COMPONENTS` | 103338 | 95125 |
| Proposals that can still change | `WASM_PROPOSALS` | 2274 | 4217 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 9921 | 8108 |
| Component Model without async, in a game without the validator |  | 67331 | 61536 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 69003 | 61404 |
| The same with the validator | | 73979 | 66956 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 172 KB with gzip, which Unity takes by itself, and 129 with Brotli; Tiny adds 129 and 95, without a network 109 and 80, and [the smallest app](../unity/settings.md#the-smallest-app) 77 and 59 ([measured](research/2026-12-27-later-on-the-web.md#with-requests) on 2026-12-28 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
