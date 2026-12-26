# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 184.1 | 178.3 |
| **Tiny**, for modules from a server | 116.6 | 107.0 |
| Validator | 10.3 | 10.4 |
| SIMD | 10.0 | 9.6 |
| Relaxed SIMD | 2.2 | 0.9 |
| Exceptions | 5.8 | 5.7 |
| Tail calls | 1.5 | 1.1 |
| Typed references | 24.8 | 24.5 |
| Objects | 16.9 | 17.7 |
| Other memories | 3.7 | 2.7 |
| Memory in pieces | 2.0 | 1.7 |
| WASI | 6.0 | 6.1 |
| Saved states | 6.6 | 7.4 |
| Saved starts | 3.7 | 2.0 |
| Pausing | 7.3 | 6.7 |
| Stacks | 7.9 | 7.2 |
| Joining | 6.6 | 6.6 |
| Services | 8.7 | 9.2 |
| Calls of a trap | 5.4 | 4.5 |
| Unity components | 14.4 | 20.8 |
| Modules from a server | 4.2 | 4.9 |
| Kept modules | 5.2 | 3.8 |
| Programs for threads | 5.3 | 3.5 |
| Signed modules | 9.7 | 12.3 |
| Component Model | 98.0 | 93.2 |
| Async in components | 22.2 | 18.5 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
