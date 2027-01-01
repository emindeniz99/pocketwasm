# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `dd6c001379439219`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | `FULL` | 251055 | 242601 |
| **Tiny**, which a new project has | `TINY` | 181716 | 175908 |
| Tiny, in a game that asks no server | `OFFLINE` | 150124 | 142742 |
| The smallest: that, without all that Tiny has for later | `LEAN` | 113108 | 105160 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 12733 | 12356 |
| SIMD | `WASM_NO_SIMD` | 13491 | 12809 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1036 | 286 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 5218 | 5736 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 689 | 26 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24172 | 22207 |
| Objects | `WASM_NO_GC` | 19079 | 17828 |
| Other memories | `WASM_NO_MEMORIES` | 2363 | 1832 |
| Memory in pieces | `WASM_NO_PIECES` | 10772 | 9973 |
| Translated modules | `WASM_NO_LOWERED` | 8285 | 8524 |
| WASI | `WASM_NO_WASI` | 4307 | 6317 |
| Saved states | `WASM_NO_SNAPSHOTS` | 17435 | 15574 |
| Saved starts | `WASM_NO_SAVED_START` | 8246 | 7139 |
| Pausing | `WASM_NO_PAUSE` | 39933 | 37646 |
| Stacks | `WASM_NO_STACKS` | 10099 | 10173 |
| Joining | `WASM_NO_JOIN` | 5673 | 5633 |
| Services | `WASM_NO_SERVICES` | 43745 | 39367 |
| Files for programs | `WASM_NO_FILES` | 11487 | 11599 |
| Calls of a trap | `WASM_NO_TRACES` | 4807 | 4545 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 1313 | 769 |
| Unity components | `WASM_NO_BEHAVIOUR` | 43781 | 54998 |
| Modules from a server | `WASM_NO_URL` | 32812 | 32452 |
| Requests of modules | `WASM_NO_HTTP` | 25969 | 23230 |
| Kept modules | `WASM_NO_LOADER` | 8521 | 7158 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 22030 | 14649 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 32744 | 30493 |
| Async in components | `WASM_NO_ASYNC` | 22063 | 20743 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 1449 | 3083 |
| The browser's engine | `WASM_BROWSER` | 205 | 1134 |
| Signed modules | `WASM_SIGNATURES` | 6402 | 9580 |
| One class for all guests | `WASM_GUESTS` | 57029 | 50705 |
| Modules as C# | `WASM_COMPILED` | 7684 | 2956 |
| Component Model | `WASM_COMPONENTS` | 101510 | 95451 |
| Proposals that can still change | `WASM_PROPOSALS` | 3256 | 5678 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 6518 | 7288 |
| Component Model without async, in a game without the validator |  | 70920 | 62488 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 69724 | 62078 |
| The same with the validator | | 73382 | 67727 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 172 KB with gzip, which Unity takes by itself, and 129 with Brotli; Tiny adds 129 and 95, without a network 109 and 80, and [the smallest app](../unity/settings.md#the-smallest-app) 77 and 59 ([measured](research/2026-12-27-later-on-the-web.md#with-requests) on 2026-12-28 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
