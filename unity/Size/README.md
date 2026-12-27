# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 201.5 | 194.6 |
| **Tiny**, for modules from a server | 130.4 | 122.0 |
| Validator | 11.0 | 11.2 |
| SIMD | 10.0 | 10.7 |
| Relaxed SIMD | 1.5 | 0.0 |
| Exceptions | 4.0 | 5.0 |
| Tail calls | 0.9 | 0.2 |
| Typed references | 24.9 | 23.8 |
| Objects | 20.4 | 19.0 |
| Other memories | 2.5 | 1.5 |
| Memory in pieces | 2.2 | 1.2 |
| WASI | 4.7 | 4.0 |
| Saved states | 6.4 | 6.9 |
| Saved starts | 2.7 | 1.7 |
| Pausing | 6.9 | 6.2 |
| Stacks | 7.0 | 7.0 |
| Joining | 4.7 | 5.8 |
| Services | 24.8 | 24.2 |
| Calls of a trap | 4.8 | 3.2 |
| Unity components | 17.2 | 20.6 |
| Modules from a server | 3.5 | 3.2 |
| Kept modules | 4.3 | 2.4 |
| Programs for threads | 3.3 | 3.2 |
| Signed modules | 5.2 | 9.6 |
| One class for all guests | 39.0 | 35.6 |
| Plugins for them | 8.2 | 7.9 |
| Scripts for them | 25.8 | 24.2 |
| Component Model | 99.0 | 92.9 |
| Async in components | 22.0 | 20.0 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
