# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `c7dcebd8c7351410`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. For the last two Unity's manual names no default; [Defaults.cs](research/scripts/unity-defaults/Defaults.cs) prints what a new project has, and nobody has run it yet. One more thing is not settled: whether Unity gives il2cpp the option `EnableFullSharing` for that. It would change Tiny by less than 3 KB and the core alone by 4.
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 201362 | 194978 |
| **Tiny**, for modules from a server | `TINY` | 130411 | 121999 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 10497 | 11556 |
| SIMD | `WASM_NO_SIMD` | 10267 | 11228 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 886 | 519 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3826 | 5046 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 552 | 354 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24762 | 24013 |
| Objects | `WASM_NO_GC` | 19702 | 19220 |
| Other memories | `WASM_NO_MEMORIES` | 1942 | 1900 |
| Memory in pieces | `WASM_NO_PIECES` | 2041 | 1339 |
| WASI | `WASM_NO_WASI` | 4723 | 4162 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6656 | 7131 |
| Saved starts | `WASM_NO_SAVED_START` | 2671 | 2077 |
| Pausing | `WASM_NO_PAUSE` | 7102 | 6575 |
| Stacks | `WASM_NO_STACKS` | 7260 | 7121 |
| Joining | `WASM_NO_JOIN` | 4177 | 6082 |
| Services | `WASM_NO_SERVICES` | 24484 | 24309 |
| Calls of a trap | `WASM_NO_TRACES` | 4797 | 3516 |
| Unity components | `WASM_NO_BEHAVIOUR` | 16959 | 20974 |
| Modules from a server | `WASM_NO_URL` | 3255 | 3574 |
| Kept modules | `WASM_NO_LOADER` | 3710 | 2894 |
| Plugins for them | `WASM_NO_GUEST_PLUGINS` | 14143 | 8514 |
| Scripts for them | `WASM_NO_GUEST_SCRIPTS` | 26952 | 23511 |
| Async in components | `WASM_NO_ASYNC` | 21193 | 19963 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Programs for threads | `WASM_ATOMICS` | 3518 | 2947 |
| The browser's engine | `WASM_BROWSER` | 39 | 125 |
| Signed modules | `WASM_SIGNATURES` | 5356 | 9113 |
| One class for all guests | `WASM_GUESTS` | 45739 | 36044 |
| Component Model | `WASM_COMPONENTS` | 99076 | 92933 |
| Proposals that can still change | `WASM_PROPOSALS` | 3508 | 3202 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4583 | 5063 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 8554 | 2807 |
| Modules that tools/lower made simple, with objects, on top of Tiny | `WASM_LOWERED` | 4406 | 2463 |

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63831 | 54859 |
| The same with the validator | | 68771 | 61518 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
