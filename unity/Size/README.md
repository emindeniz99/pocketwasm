# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 200.2 | 194.6 |
| **Tiny**, for modules from a server | 130.2 | 122.7 |
| Validator | 9.2 | 12.8 |
| SIMD | 9.8 | 11.6 |
| Relaxed SIMD | 0.2 | 0.5 |
| Exceptions | 3.7 | 4.9 |
| Tail calls | 0.0 | 0.6 |
| Typed references | 23.9 | 24.3 |
| Objects | 19.1 | 19.4 |
| Other memories | 2.1 | 1.8 |
| Memory in pieces | 1.1 | 2.1 |
| WASI | 3.9 | 5.3 |
| Saved states | 5.3 | 7.3 |
| Saved starts | 1.7 | 3.0 |
| Pausing | 5.8 | 6.4 |
| Stacks | 6.3 | 8.3 |
| Joining | 4.4 | 5.8 |
| Services | 23.8 | 24.7 |
| Calls of a trap | 3.3 | 3.7 |
| Unity components | 17.1 | 21.4 |
| Modules from a server | 3.2 | 3.5 |
| Kept modules | 3.4 | 3.6 |
| Programs for threads | 3.8 | 2.3 |
| Signed modules | 6.4 | 8.9 |
| Component Model | 99.6 | 92.7 |
| Async in components | 21.2 | 20.5 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
