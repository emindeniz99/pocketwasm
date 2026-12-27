# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `7507e397e5b52ae9`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 201359 | 195209 |
| **Tiny**, for modules from a server | `TINY` | 130604 | 122389 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 10432 | 11668 |
| SIMD | `WASM_NO_SIMD` | 10680 | 11870 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1078 | 562 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 4036 | 4850 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 702 | 366 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24648 | 23866 |
| Objects | `WASM_NO_GC` | 19421 | 19201 |
| Other memories | `WASM_NO_MEMORIES` | 2273 | 1379 |
| Memory in pieces | `WASM_NO_PIECES` | 2435 | 1279 |
| WASI | `WASM_NO_WASI` | 4910 | 4108 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6893 | 6983 |
| Saved starts | `WASM_NO_SAVED_START` | 3347 | 2106 |
| Pausing | `WASM_NO_PAUSE` | 7637 | 6415 |
| Stacks | `WASM_NO_STACKS` | 7135 | 7030 |
| Joining | `WASM_NO_JOIN` | 4924 | 6047 |
| Services | `WASM_NO_SERVICES` | 24723 | 24304 |
| Calls of a trap | `WASM_NO_TRACES` | 4963 | 3403 |
| Unity components | `WASM_NO_BEHAVIOUR` | 17425 | 20732 |
| Modules from a server | `WASM_NO_URL` | 3500 | 3770 |
| Kept modules | `WASM_NO_LOADER` | 3696 | 2937 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 12234 | 8469 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 26239 | 23706 |
| Async in components | `WASM_NO_ASYNC` | 20797 | 20210 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3215 | 3022 |
| The browser's engine | `WASM_BROWSER` | 256 | 134 |
| Signed modules | `WASM_SIGNATURES` | 5076 | 9220 |
| One class for all guests | `WASM_GUESTS` | 42548 | 36132 |
| Component Model | `WASM_COMPONENTS` | 98306 | 93253 |
| Proposals that can still change | `WASM_PROPOSALS` | 3267 | 3340 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4377 | 5021 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 8347 | 2944 |
| Translated modules | `WASM_LOWERED` | 7809 | 5775 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63669 | 55283 |
| The same with the validator | | 68559 | 61781 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

In a WebGL build Full adds 148 KB with gzip, which Unity takes by itself, and 113 with Brotli; Tiny adds 101 and 73 ([measured](research/2026-12-27-the-size-in-webgl.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
