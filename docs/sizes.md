# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `a5470dbbbdf8d653`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, all of WebAssembly 3.0 | `FULL` | 249032 | 240765 |
| **Tiny**, which a new project has | `TINY` | 178924 | 174099 |
| Tiny, in a game that asks no server | `OFFLINE` | 148363 | 141108 |
| The smallest: that, without all that Tiny has for later | `LEAN` | 111322 | 103249 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 12837 | 12435 |
| SIMD | `WASM_NO_SIMD` | 13898 | 12227 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1079 | 522 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 5617 | 6867 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 905 | 654 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 23937 | 22407 |
| Objects | `WASM_NO_GC` | 18427 | 17006 |
| Other memories | `WASM_NO_MEMORIES` | 3204 | 3039 |
| Memory in pieces | `WASM_NO_PIECES` | 10616 | 9911 |
| Translated modules | `WASM_NO_LOWERED` | 8787 | 9429 |
| WASI | `WASM_NO_WASI` | 4571 | 6638 |
| Saved states | `WASM_NO_SNAPSHOTS` | 17191 | 15441 |
| Saved starts | `WASM_NO_SAVED_START` | 8091 | 8585 |
| Pausing | `WASM_NO_PAUSE` | 40320 | 37703 |
| Stacks | `WASM_NO_STACKS` | 11039 | 10091 |
| Joining | `WASM_NO_JOIN` | 6082 | 6345 |
| Services | `WASM_NO_SERVICES` | 43628 | 39336 |
| Files for programs | `WASM_NO_FILES` | 11479 | 11587 |
| Calls of a trap | `WASM_NO_TRACES` | 5246 | 5002 |
| Faster on phones | `WASM_NO_SECOND_SWITCH` | 1418 | 1169 |
| Unity components | `WASM_NO_BEHAVIOUR` | 42484 | 53801 |
| Modules from a server | `WASM_NO_URL` | 33633 | 32107 |
| Requests of modules | `WASM_NO_HTTP` | 25837 | 23851 |
| Kept modules | `WASM_NO_LOADER` | 9267 | 8511 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 22390 | 15447 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 32662 | 30435 |
| Async in components | `WASM_NO_ASYNC` | 21204 | 22387 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 1919 | 2805 |
| The browser's engine | `WASM_BROWSER` | 52 | 328 |
| Signed modules | `WASM_SIGNATURES` | 6669 | 9665 |
| One class for all guests | `WASM_GUESTS` | 56922 | 49883 |
| Modules as C# | `WASM_COMPILED` | 8970 | 2121 |
| Component Model | `WASM_COMPONENTS` | 100307 | 96113 |
| Proposals that can still change | `WASM_PROPOSALS` | 4454 | 5493 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 7023 | 7629 |
| Component Model without async, in a game without the validator |  | 71452 | 61922 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 69823 | 61934 |
| The same with the validator | | 72817 | 67486 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 172 KB with gzip, which Unity takes by itself, and 129 with Brotli; Tiny adds 129 and 95, without a network 109 and 80, and [the smallest app](../unity/settings.md#the-smallest-app) 77 and 59 ([measured](research/2026-12-27-later-on-the-web.md#with-requests) on 2026-12-28 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
