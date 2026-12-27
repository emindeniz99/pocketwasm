# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 201.4 | 195.2 |
| **Tiny**, for modules from a server | 130.6 | 122.4 |
| Validator | 10.4 | 11.7 |
| SIMD | 10.7 | 11.9 |
| Relaxed SIMD | 1.1 | 0.6 |
| Exceptions | 4.0 | 4.8 |
| Tail calls | 0.7 | 0.4 |
| Typed references | 24.6 | 23.9 |
| Objects | 19.4 | 19.2 |
| Other memories | 2.3 | 1.4 |
| Memory in pieces | 2.4 | 1.3 |
| WASI | 4.9 | 4.1 |
| Saved states | 6.9 | 7.0 |
| Saved starts | 3.3 | 2.1 |
| Pausing | 7.6 | 6.4 |
| Stacks | 7.1 | 7.0 |
| Joining | 4.9 | 6.0 |
| Services | 24.7 | 24.3 |
| Calls of a trap | 5.0 | 3.4 |
| Unity components | 17.4 | 20.7 |
| Modules from a server | 3.5 | 3.8 |
| Kept modules | 3.7 | 2.9 |
| Programs for threads | 3.2 | 3.0 |
| The browser's engine | 0.3 | 0.1 |
| Translated modules | 7.8 | 5.8 |
| Signed modules | 5.1 | 9.2 |
| One class for all guests | 42.5 | 36.1 |
| Plugins for them | 12.2 | 8.5 |
| Scripts for them | 26.2 | 23.7 |
| Component Model | 98.3 | 93.3 |
| Async in components | 20.8 | 20.2 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: on a phone 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
