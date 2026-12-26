# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 199.1 | 194.0 |
| **Tiny**, for modules from a server | 130.2 | 122.2 |
| Validator | 9.3 | 11.4 |
| SIMD | 9.9 | 11.7 |
| Relaxed SIMD | 0.6 | 0.6 |
| Exceptions | 2.7 | 5.2 |
| Tail calls | 1.0 | 0.4 |
| Typed references | 23.3 | 24.1 |
| Objects | 18.0 | 19.2 |
| Other memories | 1.1 | 1.8 |
| Memory in pieces | 1.1 | 2.0 |
| WASI | 3.2 | 5.0 |
| Saved states | 5.4 | 7.2 |
| Saved starts | 1.2 | 2.1 |
| Pausing | 5.1 | 5.4 |
| Stacks | 5.9 | 7.6 |
| Joining | 3.6 | 6.2 |
| Services | 23.7 | 24.8 |
| Calls of a trap | 3.0 | 3.5 |
| Unity components | 18.4 | 22.2 |
| Modules from a server | 2.8 | 3.7 |
| Kept modules | 2.5 | 4.2 |
| Programs for threads | 4.3 | 2.9 |
| Signed modules | 6.5 | 9.2 |
| Component Model | 98.5 | 91.4 |
| Async in components | 20.7 | 20.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
