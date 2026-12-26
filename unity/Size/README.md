# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 184.3 | 179.0 |
| **Tiny**, for modules from a server | 116.7 | 107.9 |
| Validator | 9.9 | 11.1 |
| SIMD | 9.5 | 10.1 |
| Relaxed SIMD | 0.7 | 1.3 |
| Exceptions | 4.9 | 5.7 |
| Tail calls | 0.1 | 1.3 |
| Typed references | 23.6 | 25.2 |
| Objects | 16.1 | 17.4 |
| Other memories | 3.1 | 3.0 |
| Memory in pieces | 2.6 | 2.2 |
| WASI | 5.2 | 6.8 |
| Saved states | 6.7 | 7.8 |
| Saved starts | 3.3 | 2.9 |
| Pausing | 7.5 | 7.6 |
| Stacks | 7.8 | 8.0 |
| Joining | 5.5 | 6.5 |
| Services | 7.9 | 9.1 |
| Calls of a trap | 6.0 | 5.3 |
| Unity components | 14.4 | 20.2 |
| Modules from a server | 4.1 | 5.2 |
| Kept modules | 4.8 | 4.8 |
| Programs for threads | 5.6 | 3.1 |
| Signed modules | 9.3 | 11.3 |
| Component Model | 99.9 | 94.8 |
| Async in components | 23.3 | 19.9 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
