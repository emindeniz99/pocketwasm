# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 199.7 | 194.1 |
| **Tiny**, for modules from a server | 129.9 | 122.1 |
| Validator | 9.7 | 11.6 |
| SIMD | 10.4 | 11.7 |
| Relaxed SIMD | 0.1 | 0.5 |
| Exceptions | 3.3 | 5.4 |
| Tail calls | 0.1 | 0.5 |
| Typed references | 24.2 | 24.3 |
| Objects | 18.8 | 19.3 |
| Other memories | 1.7 | 1.9 |
| Memory in pieces | 1.6 | 2.3 |
| WASI | 3.4 | 4.9 |
| Saved states | 5.8 | 7.1 |
| Saved starts | 1.8 | 2.3 |
| Pausing | 5.6 | 5.6 |
| Stacks | 5.8 | 7.8 |
| Joining | 4.2 | 6.0 |
| Services | 24.3 | 25.1 |
| Calls of a trap | 3.6 | 3.8 |
| Unity components | 18.4 | 21.1 |
| Modules from a server | 3.3 | 3.6 |
| Kept modules | 3.3 | 3.7 |
| Programs for threads | 4.0 | 2.6 |
| Signed modules | 6.0 | 8.8 |
| One class for all guests | 39.0 | 35.6 |
| Plugins for them | 8.2 | 7.9 |
| Scripts for them | 25.8 | 24.2 |
| Component Model | 98.1 | 91.4 |
| Async in components | 20.9 | 19.6 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
