# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 200.5 | 194.3 |
| **Tiny**, for modules from a server | 127.6 | 119.6 |
| Validator | 10.1 | 12.1 |
| SIMD | 10.5 | 12.3 |
| Relaxed SIMD | 0.7 | 0.3 |
| Exceptions | 3.6 | 4.8 |
| Tail calls | 0.3 | 0.2 |
| Typed references | 24.4 | 23.3 |
| Objects | 19.8 | 18.0 |
| Other memories | 2.3 | 2.0 |
| Memory in pieces | 0.6 | 1.0 |
| WASI | 4.7 | 5.2 |
| Saved states | 6.1 | 8.4 |
| Saved starts | 2.4 | 2.5 |
| Pausing | 9.6 | 9.2 |
| Stacks | 6.8 | 8.3 |
| Joining | 4.8 | 7.0 |
| Services | 16.4 | 15.0 |
| Files for programs | 8.8 | 9.6 |
| Calls of a trap | 4.1 | 4.0 |
| Unity components | 24.7 | 26.9 |
| Modules from a server | 6.2 | 6.6 |
| Kept modules | 5.0 | 5.9 |
| Translated modules | 5.8 | 3.9 |
| Programs for threads | 3.9 | 2.6 |
| The browser's engine | 0.4 | 0.9 |
| Signed modules | 6.6 | 9.3 |
| One class for all guests | 50.3 | 39.9 |
| Plugins for them | 15.7 | 9.6 |
| Scripts for them | 29.6 | 27.4 |
| Component Model | 99.6 | 93.6 |
| Async in components | 21.3 | 20.2 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
