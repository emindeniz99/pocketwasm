# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 201.4 | 195.0 |
| **Tiny**, for modules from a server | 130.4 | 122.0 |
| Validator | 10.5 | 11.6 |
| SIMD | 10.3 | 11.2 |
| Relaxed SIMD | 0.9 | 0.5 |
| Exceptions | 3.8 | 5.0 |
| Tail calls | 0.6 | 0.4 |
| Typed references | 24.8 | 24.0 |
| Objects | 19.7 | 19.2 |
| Other memories | 1.9 | 1.9 |
| Memory in pieces | 2.0 | 1.3 |
| WASI | 4.7 | 4.2 |
| Saved states | 6.7 | 7.1 |
| Saved starts | 2.7 | 2.1 |
| Pausing | 7.1 | 6.6 |
| Stacks | 7.3 | 7.1 |
| Joining | 4.2 | 6.1 |
| Services | 24.5 | 24.3 |
| Calls of a trap | 4.8 | 3.5 |
| Unity components | 17.0 | 21.0 |
| Modules from a server | 3.3 | 3.6 |
| Kept modules | 3.7 | 2.9 |
| Programs for threads | 3.5 | 2.9 |
| The browser's engine | 0.0 | 0.1 |
| Signed modules | 5.4 | 9.1 |
| One class for all guests | 45.7 | 36.0 |
| Plugins for them | 14.1 | 8.5 |
| Scripts for them | 27.0 | 23.5 |
| Component Model | 99.1 | 92.9 |
| Async in components | 21.2 | 20.0 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
