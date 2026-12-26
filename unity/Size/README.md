# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 184.2 | 179.1 |
| **Tiny**, for modules from a server | 116.6 | 107.7 |
| Validator | 9.6 | 11.1 |
| SIMD | 9.1 | 9.9 |
| Relaxed SIMD | 1.0 | 1.4 |
| Exceptions | 5.0 | 5.7 |
| Tail calls | 0.4 | 1.3 |
| Typed references | 24.2 | 25.3 |
| Objects | 16.0 | 17.5 |
| Other memories | 3.3 | 2.9 |
| Memory in pieces | 2.5 | 2.1 |
| WASI | 5.3 | 6.8 |
| Saved states | 7.0 | 7.7 |
| Saved starts | 3.0 | 2.9 |
| Pausing | 7.9 | 7.7 |
| Stacks | 8.1 | 8.0 |
| Joining | 5.7 | 6.7 |
| Services | 7.9 | 9.1 |
| Calls of a trap | 6.1 | 5.3 |
| Unity components | 14.5 | 20.2 |
| Modules from a server | 4.1 | 5.3 |
| Kept modules | 4.7 | 4.9 |
| Programs for threads | 5.4 | 3.2 |
| Signed modules | 10.1 | 11.3 |
| Component Model | 99.1 | 93.8 |
| Async in components | 23.2 | 19.5 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
