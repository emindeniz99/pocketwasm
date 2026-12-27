# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `28c5ded8d175dc57`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 196216 | 189303 |
| **Tiny**, for modules from a server | `TINY` | 124337 | 114854 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 13166 | 12182 |
| SIMD | `WASM_NO_SIMD` | 12415 | 12572 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 1086 | 777 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 5201 | 6331 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 529 | 633 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 25295 | 24074 |
| Objects | `WASM_NO_GC` | 19296 | 18275 |
| Other memories | `WASM_NO_MEMORIES` | 1891 | 3279 |
| Memory in pieces | `WASM_NO_PIECES` | 1415 | 1372 |
| WASI | `WASM_NO_WASI` | 5964 | 6668 |
| Saved states | `WASM_NO_SNAPSHOTS` | 8199 | 9718 |
| Saved starts | `WASM_NO_SAVED_START` | 3080 | 3143 |
| Pausing | `WASM_NO_PAUSE` | 12025 | 10198 |
| Stacks | `WASM_NO_STACKS` | 8679 | 9734 |
| Joining | `WASM_NO_JOIN` | 7521 | 9104 |
| Services | `WASM_NO_SERVICES` | 14930 | 11973 |
| Calls of a trap | `WASM_NO_TRACES` | 5183 | 5441 |
| Unity components | `WASM_NO_BEHAVIOUR` | 23514 | 26647 |
| Modules from a server | `WASM_NO_URL` | 7455 | 7508 |
| Kept modules | `WASM_NO_LOADER` | 6252 | 7219 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 13082 | 8650 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 28538 | 26108 |
| Async in components | `WASM_NO_ASYNC` | 22772 | 21611 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 4205 | 3530 |
| Programs for threads | `WASM_ATOMICS` | 3594 | 3408 |
| The browser's engine | `WASM_BROWSER` | 266 | 177 |
| Signed modules | `WASM_SIGNATURES` | 6467 | 9419 |
| One class for all guests | `WASM_GUESTS` | 46993 | 38791 |
| Component Model | `WASM_COMPONENTS` | 97453 | 93404 |
| Proposals that can still change | `WASM_PROPOSALS` | 3853 | 4746 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4903 | 6165 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 7692 | 3302 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 64915 | 57167 |
| The same with the validator | | 70655 | 63224 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

In a WebGL build Full adds 148 KB with gzip, which Unity takes by itself, and 113 with Brotli; Tiny adds 101 and 73 ([measured](research/2026-12-27-the-size-in-webgl.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
