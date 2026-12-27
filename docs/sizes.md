# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `e2e2861edb7a92fd`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them. Minimal is Unity's stripping level when nobody chooses, High removes more.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
| **Full**, which a new project has | `FULL` | 201377 | 194978 |
| **Tiny**, for modules from a server | `TINY` | 130411 | 121999 |

| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
| Validator | `WASM_NO_VALIDATOR` | 10607 | 11556 |
| SIMD | `WASM_NO_SIMD` | 10139 | 11228 |
| Relaxed SIMD | `WASM_NO_RELAXED_SIMD` | 782 | 519 |
| Exceptions | `WASM_NO_EXCEPTIONS` | 3673 | 5046 |
| Tail calls | `WASM_NO_TAIL_CALLS` | 568 | 354 |
| Typed references | `WASM_NO_FUNCTION_REFERENCES` | 24747 | 24013 |
| Objects | `WASM_NO_GC` | 19663 | 19220 |
| Other memories | `WASM_NO_MEMORIES` | 2015 | 1900 |
| Memory in pieces | `WASM_NO_PIECES` | 2064 | 1339 |
| WASI | `WASM_NO_WASI` | 4637 | 4162 |
| Saved states | `WASM_NO_SNAPSHOTS` | 6086 | 7131 |
| Saved starts | `WASM_NO_SAVED_START` | 2698 | 2077 |
| Pausing | `WASM_NO_PAUSE` | 7079 | 6575 |
| Stacks | `WASM_NO_STACKS` | 7238 | 7121 |
| Joining | `WASM_NO_JOIN` | 4143 | 6082 |
| Services | `WASM_NO_SERVICES` | 24445 | 24309 |
| Calls of a trap | `WASM_NO_TRACES` | 4812 | 3516 |
| Unity components | `WASM_NO_BEHAVIOUR` | 17049 | 20974 |
| Modules from a server | `WASM_NO_URL` | 3311 | 3574 |
| Kept modules | `WASM_NO_LOADER` | 3725 | 2894 |
| Async in components | `WASM_NO_ASYNC` | 21259 | 19963 |

| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
| Translated modules | `WASM_LOWERED` | 7809 | 5775 |
| Programs for threads | `WASM_ATOMICS` | 3550 | 2947 |
| Signed modules | `WASM_SIGNATURES` | 5396 | 9113 |
| Component Model | `WASM_COMPONENTS` | 99090 | 92933 |
| Proposals that can still change | `WASM_PROPOSALS` | 3527 | 3202 |
| The instructions of the stack switching proposal | `WASM_SWITCHING` | 4486 | 5063 |
| Modules as C#, only the place for them | `WASM_COMPILED` | 8466 | 2807 |

The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | 63831 | 54859 |
| The same with the validator | | 68771 | 61518 |

`UnityWebRequest` adds 135156 bytes with Minimal and 231151 with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14% larger.
