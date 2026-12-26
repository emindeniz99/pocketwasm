# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 199.6 | 194.6 |
| **Tiny**, for modules from a server | 130.4 | 122.6 |
| Validator | 10.2 | 12.2 |
| SIMD | 11.2 | 11.8 |
| Relaxed SIMD | 0.7 | 0.8 |
| Exceptions | 4.0 | 5.3 |
| Tail calls | 0.3 | 0.5 |
| Typed references | 24.3 | 24.2 |
| Objects | 19.5 | 19.2 |
| Other memories | 1.9 | 2.3 |
| Memory in pieces | 1.7 | 2.4 |
| WASI | 4.0 | 4.8 |
| Saved states | 5.8 | 7.6 |
| Saved starts | 2.3 | 2.4 |
| Pausing | 5.9 | 10.8 |
| Stacks | 6.7 | 8.4 |
| Joining | 4.4 | 6.3 |
| Services | 24.9 | 24.7 |
| Calls of a trap | 3.6 | 4.0 |
| Modules from a server | 3.2 | 3.9 |
| Kept modules | 3.4 | 4.3 |
| Programs for threads | 3.3 | 2.6 |
| Signed modules | 5.6 | 8.8 |
| Component Model | 96.7 | 91.4 |
| Async in components | 20.3 | 20.4 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
