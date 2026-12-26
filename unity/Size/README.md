# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 199.9 | 193.9 |
| **Tiny**, for modules from a server | 130.2 | 121.2 |
| Validator | 11.6 | 11.8 |
| SIMD | 10.7 | 12.3 |
| Relaxed SIMD | 0.7 | 1.4 |
| Exceptions | 3.7 | 5.4 |
| Tail calls | 0.6 | 0.8 |
| Typed references | 25.2 | 24.1 |
| Objects | 20.3 | 19.2 |
| Other memories | 1.6 | 2.5 |
| Memory in pieces | 2.4 | 1.7 |
| WASI | 4.6 | 5.1 |
| Saved states | 6.4 | 8.2 |
| Saved starts | 3.6 | 2.4 |
| Pausing | 6.4 | 6.8 |
| Stacks | 7.6 | 7.9 |
| Joining | 4.4 | 7.4 |
| Services | 25.2 | 25.0 |
| Calls of a trap | 4.9 | 3.9 |
| Modules from a server | 3.9 | 4.6 |
| Kept modules | 3.6 | 3.9 |
| Translated modules | 7.4 | 5.3 |
| Programs for threads | 3.3 | 2.5 |
| Signed modules | 5.7 | 8.9 |
| Component Model | 96.9 | 91.4 |
| Async in components | 20.7 | 21.2 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
