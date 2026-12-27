# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 200.5 | 194.6 |
| **Tiny**, for modules from a server | 120.6 | 111.7 |
| Validator | 10.3 | 12.5 |
| SIMD | 10.7 | 12.6 |
| Relaxed SIMD | 0.4 | 0.6 |
| Exceptions | 4.2 | 5.2 |
| Tail calls | 0.5 | 0.0 |
| Typed references | 24.6 | 23.5 |
| Objects | 20.0 | 18.2 |
| Other memories | 2.4 | 2.1 |
| Memory in pieces | 0.8 | 1.0 |
| WASI | 4.9 | 5.2 |
| Saved states | 6.1 | 8.2 |
| Saved starts | 2.8 | 2.5 |
| Pausing | 9.6 | 9.1 |
| Stacks | 7.2 | 8.3 |
| Joining | 5.1 | 6.9 |
| Services | 16.6 | 15.2 |
| Files for programs | 8.9 | 9.7 |
| Calls of a trap | 4.5 | 4.3 |
| Unity components | 24.9 | 27.2 |
| Modules from a server | 6.0 | 6.9 |
| Kept modules | 5.5 | 5.8 |
| Translated modules | 4.3 | 4.6 |
| Programs for threads | 3.5 | 2.7 |
| The browser's engine | 0.2 | 0.8 |
| Signed modules | 6.2 | 9.3 |
| One class for all guests | 49.9 | 39.7 |
| Plugins for them | 15.5 | 9.5 |
| Scripts for them | 29.3 | 26.9 |
| Component Model | 99.3 | 93.6 |
| Async in components | 21.9 | 20.1 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
