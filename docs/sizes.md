# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `4eae6b6d479de8e5`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | `FULL` | 240634 | 233236 |
| **Tiny**, which a new project has | `TINY` | 175691 | 170273 |
| Tiny, in a game that asks no server | `OFFLINE` | 144648 | 136594 |
| The smallest: that, without all that Tiny has for later | `LEAN` | 105265 | 98863 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 11491 | 10176 |
| SIMD | `WASM_NO_SIMD` | 12915 | 10083 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1061 | 866 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 7990 | 5333 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 1482 | 830 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23430 | 20773 |
| Objects | `WASM_NO_GC` | 17038 | 14609 |
| Other memories | `WASM_NO_MEMORIES` | 4487 | 2721 |
| Memory in pieces | `WASM_NO_PIECES` | 10226 | 8131 |
| Translated modules | `WASM_NO_LOWERED` | 9735 | 7040 |
| WASI | `WASM_NO_WASI` | 6560 | 4903 |
| Saved states | `WASM_NO_SNAPSHOTS` | 13442 | 11657 |
| Saved starts | `WASM_NO_SAVED_START` | 7113 | 5017 |
| Pausing | `WASM_NO_PAUSE` | 38185 | 35615 |
| Stacks | `WASM_NO_STACKS` | 10387 | 9063 |
| Joining | `WASM_NO_JOIN` | 8099 | 5181 |
| Services | `WASM_NO_SERVICES` | 40014 | 36620 |
| Files for programs | `WASM_NO_FILES` | 11033 | 9556 |
| Calls of a trap | `WASM_NO_TRACES` | 7281 | 5048 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 2627 | 729 |
| Unity components | `WASM_NO_BEHAVIOUR` | 34477 | 46831 |
| Modules from a server | `WASM_NO_URL` | 33628 | 30752 |
| Requests of modules | `WASM_NO_HTTP` | 24448 | 23669 |
| Kept modules | `WASM_NO_LOADER` | 9280 | 5693 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 18162 | 16270 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 27522 | 26947 |
| Async in components | `WASM_NO_ASYNC` | 25160 | 21353 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 2559 | 3087 |
| The browser's engine | `WASM_BROWSER` | 463 | 926 |
| Signed modules | `WASM_SIGNATURES` | 7814 | 11953 |
| One class for all guests | `WASM_GUESTS` | 51261 | 48915 |
| Fast JavaScript | `WASM_FAST_JAVASCRIPT` | 205312 | 209641 |
| Fast Lua | `WASM_FAST_LUA` | 180503 | 182470 |
| Modules as C# | `WASM_COMPILED` | 11167 | 2738 |
| Component Model | `WASM_COMPONENTS` | 103454 | 97456 |
| Proposals that can still change | `WASM_PROPOSALS` | 5211 | 5847 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 9846 | 11025 |
| Component Model without async, in a game without the validator |  | 68714 | 61145 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 68499 | 61761 |
| The same with the validator | | 73416 | 67693 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 172 KB with gzip, which Unity takes by itself, and 129 with Brotli; Tiny adds 129 and 95, without a network 109 and 80, and [the smallest app](../unity/settings.md#the-smallest-app) 77 and 59 ([measured](research/2026-12-27-later-on-the-web.md#with-requests) on 2026-12-28 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
