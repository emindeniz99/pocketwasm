# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 201.8 | 195.4 |
| **Tiny**, for modules from a server | 132.8 | 124.0 |
| Validator | 9.2 | 10.8 |
| SIMD | 10.8 | 10.6 |
| Relaxed SIMD | 0.1 | 1.3 |
| Exceptions | 3.7 | 4.7 |
| Tail calls | 0.3 | 0.6 |
| Typed references | 24.2 | 24.1 |
| Objects | 18.2 | 18.5 |
| Other memories | 2.0 | 2.5 |
| Memory in pieces | 1.3 | 1.2 |
| WASI | 3.6 | 4.6 |
| Saved states | 5.6 | 6.5 |
| Saved starts | 2.0 | 2.5 |
| Pausing | 5.7 | 5.6 |
| Stacks | 5.7 | 7.1 |
| Joining | 4.6 | 6.7 |
| Services | 24.5 | 24.3 |
| Calls of a trap | 3.3 | 3.6 |
| Unity components | 16.8 | 21.6 |
| Modules from a server | 3.5 | 3.9 |
| Kept modules | 3.0 | 3.7 |
| Programs for threads | 3.9 | 3.1 |
| Signed modules | 5.4 | 9.6 |
| Component Model | 98.2 | 92.4 |
| Async in components | 21.2 | 19.2 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
