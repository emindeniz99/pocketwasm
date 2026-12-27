# What the package adds to a Unity game

`tools/sizes.py` of the repository builds [the game of this folder](Program.cs) with and without each part and writes the difference into this table, into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows, and into the [documents](../../docs/sizes.md). KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|
| **Full**, which a new project has | 200.4 | 194.1 |
| **Tiny**, for modules from a server | 127.7 | 119.5 |
| Validator | 9.9 | 12.3 |
| SIMD | 10.2 | 12.3 |
| Relaxed SIMD | 0.2 | 0.1 |
| Exceptions | 4.0 | 4.9 |
| Tail calls | 0.4 | 0.1 |
| Typed references | 24.3 | 23.3 |
| Objects | 19.5 | 18.0 |
| Other memories | 2.5 | 1.5 |
| Memory in pieces | 0.5 | 1.0 |
| WASI | 4.7 | 5.3 |
| Saved states | 6.0 | 8.1 |
| Saved starts | 2.3 | 2.5 |
| Pausing | 9.3 | 8.9 |
| Stacks | 7.0 | 8.4 |
| Joining | 4.9 | 6.8 |
| Services | 16.5 | 14.6 |
| Files for programs | 8.5 | 10.2 |
| Calls of a trap | 4.7 | 3.9 |
| Unity components | 24.6 | 26.8 |
| Modules from a server | 5.8 | 6.9 |
| Kept modules | 5.0 | 5.9 |
| Translated modules | 5.2 | 4.0 |
| Programs for threads | 3.8 | 2.7 |
| The browser's engine | 0.3 | 0.6 |
| Signed modules | 6.4 | 9.2 |
| One class for all guests | 50.3 | 39.9 |
| Plugins for them | 15.8 | 9.6 |
| Scripts for them | 29.6 | 27.0 |
| Component Model | 99.4 | 93.9 |
| Async in components | 21.8 | 20.3 |
| `UnityWebRequest`, for a game that does not use it yet | 135.2 | 231.2 |

Full and Tiny are what the package adds, the component included. A line of a part is what a game saves without it, and for the parts that are not in Full what it pays for them.
The game uses each part that it has. With High a game that does not use a class of the package has nothing of it, so there the lines are the most that a part can weigh. It uses `UnityWebRequest` by itself, as most games do. One that does not also pays the last line for modules from a server, and Unity's C++ behind it: in an APK 550 to 620 KB together.

Read a line as good to about 3 KB: zip packs the whole program again each time.
