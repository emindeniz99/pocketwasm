# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `06258a8ef0c53eed`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | `FULL` | 360299 | 361583 |
| **Tiny**, which a new project has | `TINY` | 181202 | 176354 |
| Tiny, in a game that asks no server | `OFFLINE` | 150717 | 142437 |
| The smallest: that, without all that Tiny has for later | `LEAN` | 113707 | 106078 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 11867 | 13144 |
| SIMD | `WASM_NO_SIMD` | 13190 | 13335 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 209 | 1530 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4339 | 6243 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 64 | 602 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23895 | 22749 |
| Objects | `WASM_NO_GC` | 19029 | 18263 |
| Other memories | `WASM_NO_MEMORIES` | 1918 | 3099 |
| Memory in pieces | `WASM_NO_PIECES` | 9489 | 10764 |
| Translated modules | `WASM_NO_LOWERED` | 8331 | 8473 |
| WASI | `WASM_NO_WASI` | 3346 | 5658 |
| Saved states | `WASM_NO_SNAPSHOTS` | 17416 | 16003 |
| Saved starts | `WASM_NO_SAVED_START` | 6820 | 7635 |
| Pausing | `WASM_NO_PAUSE` | 38975 | 38844 |
| Stacks | `WASM_NO_STACKS` | 9577 | 10645 |
| Joining | `WASM_NO_JOIN` | 4212 | 6280 |
| Services | `WASM_NO_SERVICES` | 42274 | 39578 |
| Files for programs | `WASM_NO_FILES` | 10730 | 12261 |
| Sockets | `WASM_NO_SOCKETS` | 108167 | 116623 |
| Calls of a trap | `WASM_NO_TRACES` | 4560 | 5405 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 562 | 1060 |
| Unity components | `WASM_NO_BEHAVIOUR` | 42486 | 55306 |
| Modules from a server | `WASM_NO_URL` | 32852 | 32974 |
| Requests of modules | `WASM_NO_HTTP` | 25787 | 24428 |
| Kept modules | `WASM_NO_LOADER` | 8622 | 7707 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 22181 | 15657 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 33878 | 30910 |
| Async in components | `WASM_NO_ASYNC` | 21832 | 20837 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 2135 | 2381 |
| The browser's engine | `WASM_BROWSER` | 750 | 698 |
| Signed modules | `WASM_SIGNATURES` | 4885 | 9061 |
| One class for all guests | `WASM_GUESTS` | 58307 | 51493 |
| Modules as C# | `WASM_COMPILED` | 7542 | 2663 |
| Component Model | `WASM_COMPONENTS` | 104030 | 96127 |
| Proposals that can still change | `WASM_PROPOSALS` | 3983 | 4422 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 6540 | 7238 |
| Component Model without async, in a game without the validator |  | 72067 | 63868 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 70001 | 62072 |
| The same with the validator | | 73563 | 68016 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 172 KB with gzip, which Unity takes by itself, and 129 with Brotli; Tiny adds 129 and 95, without a network 109 and 80, and [the smallest app](../unity/settings.md#the-smallest-app) 77 and 59 ([measured](research/2026-12-27-later-on-the-web.md#with-requests) on 2026-12-28 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
