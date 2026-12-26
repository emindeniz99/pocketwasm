# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 182.1 | 177.3 |
| **Tiny**, for modules from a server | 116.9 | 106.4 |
| Validator | 8.9 | 9.9 |
| SIMD | 9.5 | 9.7 |
| Relaxed SIMD | 0.2 | 0.1 |
| Exceptions | 4.3 | 5.7 |
| Tail calls | 0.1 | 0.1 |
| Typed references | 23.3 | 24.6 |
| Objects | 15.4 | 17.2 |
| Other memories | 1.9 | 1.6 |
| Memory in pieces | 1.7 | 1.7 |
| WASI | 4.7 | 5.4 |
| Saved states | 5.0 | 6.8 |
| Saved starts | 1.9 | 2.3 |
| Pausing | 6.1 | 8.0 |
| Stacks | 6.5 | 7.3 |
| Joining | 3.7 | 6.3 |
| Services | 7.6 | 8.8 |
| Calls of a trap | 4.6 | 3.6 |
| Modules from a server | 2.8 | 4.2 |
| Kept modules | 4.2 | 3.3 |
| Programs for threads | 6.1 | 3.7 |
| Signed modules | 10.9 | 13.2 |
| Component Model | 99.9 | 94.3 |
| Async in components | 23.2 | 19.4 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
