# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `8dbb12a47476a5fe`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | `FULL` | 227621 | 222688 |
| **Tiny**, which a new project has | `TINY` | 169781 | 164201 |
| Tiny, in a game that asks no server | `OFFLINE` | 140600 | 130200 |
| The smallest: that, without all that Tiny has for later | `LEAN` | 105000 | 100000 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 10148 | 10884 |
| SIMD | `WASM_NO_SIMD` | 9658 | 10761 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 360 | 555 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4305 | 5105 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 610 | 443 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23235 | 23427 |
| Objects | `WASM_NO_GC` | 17219 | 17815 |
| Other memories | `WASM_NO_MEMORIES` | 2000 | 2079 |
| Memory in pieces | `WASM_NO_PIECES` | 4765 | 5139 |
| Translated modules | `WASM_NO_LOWERED` | 3949 | 4374 |
| WASI | `WASM_NO_WASI` | 4095 | 4419 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6871 | 8121 |
| Saved starts | `WASM_NO_SAVED_START` | 2255 | 2926 |
| Pausing | `WASM_NO_PAUSE` | 31830 | 30926 |
| Stacks | `WASM_NO_STACKS` | 6557 | 7478 |
| Joining | `WASM_NO_JOIN` | 4311 | 5159 |
| Services | `WASM_NO_SERVICES` | 36901 | 37550 |
| Files for programs | `WASM_NO_FILES` | 8372 | 9655 |
| Calls of a trap | `WASM_NO_TRACES` | 4186 | 4643 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 1602 | 809 |
| Unity components | `WASM_NO_BEHAVIOUR` | 30955 | 48604 |
| Modules from a server | `WASM_NO_URL` | 29047 | 29872 |
| Requests of modules | `WASM_NO_HTTP` | 24145 | 23786 |
| Kept modules | `WASM_NO_LOADER` | 5521 | 5394 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 20770 | 18519 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 25938 | 26423 |
| Async in components | `WASM_NO_ASYNC` | 22786 | 19506 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3202 | 2623 |
| The browser's engine | `WASM_BROWSER` | 467 | 3 |
| Signed modules | `WASM_SIGNATURES` | 6425 | 9171 |
| One class for all guests | `WASM_GUESTS` | 52393 | 48273 |
| Fast JavaScript | `WASM_FAST_JAVASCRIPT` | 205060 | 209287 |
| Fast Lua | `WASM_FAST_LUA` | 178102 | 181934 |
| Modules as C# | `WASM_COMPILED` | 9346 | 1863 |
| Component Model | `WASM_COMPONENTS` | 104384 | 94333 |
| Proposals that can still change | `WASM_PROPOSALS` | 3873 | 3348 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 8608 | 7008 |
| Component Model without async, in a game without the validator |  | 69221 | 61932 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 68612 | 61232 |
| The same with the validator | | 73454 | 66913 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 149 KB with gzip, which Unity takes by itself, and 117 with Brotli; Tiny adds 106 and 82, and [the smallest app](../unity/settings.md#the-smallest-app) 76 and 58 ([measured](research/2026-12-27-later-on-the-web.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
